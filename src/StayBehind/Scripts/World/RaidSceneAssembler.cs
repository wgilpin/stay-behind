using Godot;
using StayBehind.Camera;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Presentation;
using System;
using System.Collections.Generic;
using System.IO;

namespace StayBehind.World;

/// <summary>
/// Instantiates declarative MapRecipe chunks under NavigationRegion3D, validates sockets and anchors
/// into a RaidMapDefinitionDto, bakes unified runtime navigation (ADR 0003), and configures
/// IsometricCameraRig and FogOfWarRenderer to the assembled dynamic MapBounds.
/// </summary>
public partial class RaidSceneAssembler : Node
{
    public const string DefaultSpikeRecipePath = "res://Data/MapRecipes/spike_woodland_approach.json";

    [Export]
    public string RecipePath { get; set; } = DefaultSpikeRecipePath;

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    [Export]
    public NodePath CameraRigPath { get; set; } = new("../IsometricCameraRig");

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    private readonly List<Node3D> _assembledChunks = new();

    public MapRecipe LoadedRecipe { get; private set; }

    public RaidMapDefinitionDto? AssembledMapDefinition { get; private set; }

    public static IReadOnlyDictionary<string, string> BuildDefaultChunkSceneCatalog()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["woodland_base"] = "res://Scenes/Chunks/WoodlandBaseChunk.tscn",
            ["rural_approach"] = "res://Scenes/Chunks/RuralApproachChunk.tscn",
            ["hedgerow_lane"] = "res://Scenes/Chunks/HedgerowLaneChunk.tscn",
            ["farmstead_poi"] = "res://Scenes/Chunks/FarmsteadPoiChunk.tscn",
            ["roadside_relay_poi"] = "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn",
        };
    }

    public static RaidMapDefinitionDto BuildDefinitionFromDescriptors(
        MapRecipe recipe,
        IEnumerable<ChunkDescriptor> descriptors)
    {
        return RaidLayoutPlanner.Plan(recipe, descriptors);
    }

    public static string ResolveEffectiveRecipePath(
        OperationSessionCoordinator coordinator,
        string configuredRecipePath)
    {
        if (coordinator != null &&
            coordinator.HasPendingRaid &&
            !string.IsNullOrWhiteSpace(coordinator.TargetRecipePath))
        {
            return coordinator.TargetRecipePath;
        }

        return configuredRecipePath;
    }

    private OperationSession ResolveOperationSession()
    {
        if (IsInsideTree())
        {
            return GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance;
        }

        return OperationSession.Instance;
    }

    public void ApplySessionRecipeOverride(OperationSessionCoordinator coordinator)
    {
        string effective = ResolveEffectiveRecipePath(coordinator, RecipePath);
        if (!string.IsNullOrWhiteSpace(effective))
        {
            RecipePath = effective;
        }
    }

    public override void _Ready()
    {
        var session = ResolveOperationSession();
        var parishAssembler = GetNodeOrNull<ParishSceneAssembler>("../ParishSceneAssembler");
        if (parishAssembler != null &&
            ParishSceneAssembler.ShouldAssembleParishForSession(session?.Coordinator, parishAssembler.ExplicitSeed))
        {
            return;
        }

        if (!AssembledMapDefinition.HasValue)
        {
            ApplySessionRecipeOverride(session?.Coordinator);
            if (!string.IsNullOrWhiteSpace(RecipePath))
            {
                AssembleFromRecipe();
            }
        }
    }

    public RaidMapDefinitionDto AssembleFromRecipe()
    {
        string json = ReadRecipeJson(RecipePath);
        MapRecipe recipe = MapRecipeLoader.ParseJson(json);
        LoadedRecipe = recipe;

        var navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        if (navigationRegion == null)
        {
            throw new InvalidOperationException(
                $"RaidSceneAssembler could not locate NavigationRegion3D at '{NavigationRegionPath}'.");
        }

        ClearAssembledChunks();

        IReadOnlyDictionary<string, string> chunkCatalog = BuildDefaultChunkSceneCatalog();
        var descriptors = new Dictionary<string, ChunkDescriptor>(StringComparer.Ordinal);

        foreach (MapRecipeChunkPlacement placement in recipe.Chunks)
        {
            if (!chunkCatalog.TryGetValue(placement.ChunkId, out string scenePath))
            {
                throw new RaidLayoutValidationException(
                    $"MapRecipe '{recipe.SiteId}' references unregistered chunkId '{placement.ChunkId}'.");
            }

            var packedScene = ResourceLoader.Load<PackedScene>(scenePath);
            if (packedScene == null)
            {
                throw new InvalidOperationException($"Failed to load chunk scene '{scenePath}'.");
            }

            var chunkInstance = packedScene.Instantiate<Node3D>();
            chunkInstance.Name = string.IsNullOrWhiteSpace(placement.InstanceId)
                ? placement.ChunkId
                : placement.InstanceId;
            chunkInstance.Position = new Vector3(placement.Origin.X, placement.Origin.Y, placement.Origin.Z);
            chunkInstance.RotationDegrees = new Vector3(0.0f, placement.RotationDegrees, 0.0f);

            uint chunkSeed = EnvironmentVisualAssets.ComputeDeterministicHash(recipe.SiteId ?? chunkInstance.Name.ToString(), 1u);
            EnvironmentVisualAssets.ReplacePlaceholderTreesInHierarchy(chunkInstance, chunkSeed);
            CoverAndWallUpgrader.UpgradeWallsAndCoverInHierarchy(chunkInstance, chunkSeed);

            navigationRegion.AddChild(chunkInstance);
            _assembledChunks.Add(chunkInstance);

            if (!descriptors.ContainsKey(placement.ChunkId))
            {
                descriptors[placement.ChunkId] = ChunkAnchorNode.ExtractChunkDescriptor(chunkInstance, scenePath);
            }
        }

        RaidMapDefinitionDto definition = BuildDefinitionFromDescriptors(recipe, descriptors.Values);
        AssembledMapDefinition = definition;

        EnsureUnifiedNavigationMesh(navigationRegion);
        if (navigationRegion.IsInsideTree())
        {
            navigationRegion.BakeNavigationMesh(false);
        }

        var cameraRig = GetNodeOrNull<IsometricCameraRig>(CameraRigPath);
        if (cameraRig != null)
        {
            cameraRig.ConfigureMapBounds(definition.Bounds);
            cameraRig.FocusOnSquadSpawns(definition.SquadSpawns, definition.BaseEntranceZone.Center);
        }

        var fogRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        fogRenderer?.ConfigureMapBounds(definition.Bounds);

        return definition;
    }

    public bool TryOpenBreachObstacle(string nodeId)
    {
        var navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        return TryOpenBreachObstacleInRegion(navigationRegion, nodeId);
    }

    public static bool TryOpenBreachObstacleInRegion(NavigationRegion3D navigationRegion, string nodeId)
    {
        bool openedAny = OpenBreachObstaclesInRegionWithoutBake(navigationRegion, nodeId);
        if (openedAny && navigationRegion.IsInsideTree())
        {
            navigationRegion.BakeNavigationMesh(false);
        }

        return openedAny;
    }

    public static bool OpenBreachObstaclesInRegionWithoutBake(NavigationRegion3D navigationRegion, string nodeId)
    {
        if (navigationRegion == null || string.IsNullOrWhiteSpace(nodeId))
        {
            return false;
        }

        bool openedAny = false;
        OpenBreachObstaclesRecursive(navigationRegion, nodeId, ref openedAny);
        return openedAny;
    }

    private static void OpenBreachObstaclesRecursive(Node node, string nodeId, ref bool openedAny)
    {
        bool isMatch =
            (node.HasMeta("breach_node_id") && string.Equals(node.GetMeta("breach_node_id").AsString(), nodeId, StringComparison.Ordinal)) ||
            string.Equals(node.Name.ToString(), nodeId, StringComparison.Ordinal);

        if (isMatch)
        {
            DisableObstacleCollidersRecursive(node);
            if (node is Node3D n3d)
            {
                if (node.HasMeta("open_rotation_y_deg"))
                {
                    float openY = node.GetMeta("open_rotation_y_deg").AsSingle();
                    n3d.RotationDegrees = new Vector3(n3d.RotationDegrees.X, openY, n3d.RotationDegrees.Z);
                }
                else
                {
                    n3d.SetMeta("breach_opened", true);
                    n3d.Visible = false;
                }
            }

            openedAny = true;
            return;
        }

        foreach (Node child in node.GetChildren())
        {
            OpenBreachObstaclesRecursive(child, nodeId, ref openedAny);
        }
    }

    private static void DisableObstacleCollidersRecursive(Node node)
    {
        if (node is CollisionShape3D cs)
        {
            cs.Disabled = true;
        }
        else if (node is CollisionObject3D co)
        {
            co.CollisionLayer = 0u;
            co.CollisionMask = 0u;
        }

        foreach (Node child in node.GetChildren())
        {
            DisableObstacleCollidersRecursive(child);
        }
    }

    private void ClearAssembledChunks()
    {
        for (int i = 0; i < _assembledChunks.Count; i++)
        {
            Node3D chunk = _assembledChunks[i];
            if (chunk != null && GodotObject.IsInstanceValid(chunk))
            {
                chunk.GetParent()?.RemoveChild(chunk);
                chunk.QueueFree();
            }
        }

        _assembledChunks.Clear();
    }

    public static void EnsureUnifiedNavigationMesh(NavigationRegion3D navigationRegion)
    {
        if (navigationRegion.NavigationMesh == null)
        {
            navigationRegion.NavigationMesh = new NavigationMesh();
        }

        NavigationMesh nm = navigationRegion.NavigationMesh;
        nm.GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders;
        nm.CellSize = 0.25f;
        nm.CellHeight = 0.25f;
        nm.AgentHeight = 2.0f;
        nm.AgentRadius = 0.5f;
        nm.AgentMaxClimb = 0.25f;
    }

    private static string ReadRecipeJson(string recipePath)
    {
        if (string.IsNullOrWhiteSpace(recipePath))
        {
            throw new MapRecipeValidationException("RaidSceneAssembler RecipePath cannot be empty.");
        }

        if (Godot.FileAccess.FileExists(recipePath))
        {
            using var file = Godot.FileAccess.Open(recipePath, Godot.FileAccess.ModeFlags.Read);
            if (file != null)
            {
                return file.GetAsText();
            }
        }

        string globalPath = recipePath.StartsWith("res://", StringComparison.OrdinalIgnoreCase)
            ? ProjectSettings.GlobalizePath(recipePath)
            : recipePath;

        if (!File.Exists(globalPath))
        {
            throw new FileNotFoundException($"MapRecipe file not found: {recipePath}", globalPath);
        }

        return File.ReadAllText(globalPath);
    }
}
