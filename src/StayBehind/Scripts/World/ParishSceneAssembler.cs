using Godot;
using StayBehind.Camera;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Presentation;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Assembles a seeded 180m x 240m ParishBlueprintDto into unified GroundBody terrain,
/// road ribbons, closed BUA house shells/hedges, and placed POI chunks under NavigationRegion3D.
/// </summary>
public partial class ParishSceneAssembler : Node
{
    public const uint TerrainCollisionLayer = 1u;
    public const uint ObstacleCollisionLayer = 4u;
    public const uint CoverCollisionLayer = 16u;

    [Export] public uint ExplicitSeed { get; set; }
    [Export] public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");
    [Export] public NodePath CameraRigPath { get; set; } = new("../IsometricCameraRig");
    [Export] public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");
    [Export] public NodePath OccupationVisibilityControllerPath { get; set; } = new("../OccupationVisibilityController");

    private readonly List<Node> _assembledNodes = new();
    private ParishGeometryPlan _assembledPlan;
    private ShaderMaterial _groundShaderMaterial;
    private readonly List<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> _chunkRoadSegments = new();
    private uint _activeSeed;

    public ParishBlueprintDto? AssembledBlueprint { get; private set; }
    public RaidMapDefinitionDto? AssembledMapDefinition { get; private set; }

    public static IReadOnlyDictionary<string, string> BuildParishChunkSceneCatalog() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ParishIds.WoodlandBaseChunkId] = "res://Scenes/Chunks/WoodlandBaseChunk.tscn",
            [ParishIds.FarmsteadPoiChunkId] = "res://Scenes/Chunks/FarmsteadPoiChunk.tscn",
            [ParishIds.RoadsideRelayPoiChunkId] = "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn",
            [ParishIds.ScavengeCottagePoiChunkId] = "res://Scenes/Chunks/ScavengeCottageChunk.tscn",
            [ParishIds.RussianGarrisonPoiChunkId] = "res://Scenes/Chunks/RussianGarrisonPoiChunk.tscn",
        };

    public static bool ShouldAssembleParishForSession(OperationSessionCoordinator coordinator, uint explicitSeed) =>
        explicitSeed > 0u || (coordinator != null && coordinator.IsParishOperation);

    public static bool ShouldSuppressChildGroundNode(string nodeName) =>
        string.Equals(nodeName, "Ground", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(nodeName, "GroundBody", StringComparison.OrdinalIgnoreCase);

    public static string PrefixBreachNodeId(string instanceId, string rawBreachId) =>
        string.IsNullOrWhiteSpace(rawBreachId) || string.IsNullOrWhiteSpace(instanceId)
            ? rawBreachId
            : ParishLayoutPlanner.NamespaceId(instanceId, rawBreachId);

    public static string PrefixOccupationId(string instanceId, string rawOccupationId) =>
        string.IsNullOrWhiteSpace(rawOccupationId) || string.IsNullOrWhiteSpace(instanceId)
            ? rawOccupationId
            : ParishLayoutPlanner.NamespaceId(instanceId, rawOccupationId);

    private OperationSession ResolveOperationSession() =>
        IsInsideTree() ? (GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance) : OperationSession.Instance;

    public override void _Ready()
    {
        if (AssembledMapDefinition.HasValue) return;
        var session = ResolveOperationSession();
        if (ShouldAssembleParishForSession(session?.Coordinator, ExplicitSeed))
            AssembleForSession(session?.Coordinator);
    }

    public RaidMapDefinitionDto AssembleForSession(OperationSessionCoordinator coordinator)
    {
        ParishBlueprintDto blueprint;
        if (coordinator == null || !coordinator.TryGetParishBlueprint(out blueprint))
        {
            uint seed = ExplicitSeed > 0u ? ExplicitSeed : 1u;
            var tempOp = Interop.CreateNewParishOperationWithSeed(seed);
            if (!Interop.TryGetParishBlueprint(tempOp, out blueprint))
                throw new InvalidOperationException($"Failed to generate ParishBlueprintDto for seed {seed}.");
        }

        return AssembleBlueprintCore(
            blueprint,
            ResolvePersistedOpenBreachIds(coordinator),
            coordinator?.DestroyedFixtureIds,
            coordinator?.ActiveFloodlightPois ?? Array.Empty<string>(),
            coordinator != null && coordinator.IsDieselLouvresOpen);
    }

    public RaidMapDefinitionDto AssembleFromBlueprint(ParishBlueprintDto blueprint) =>
        AssembleFromBlueprintWithPersistence(blueprint, openBreachIds: null, destroyedFixtureIds: null);

    public RaidMapDefinitionDto AssembleFromBlueprintWithPersistence(
        ParishBlueprintDto blueprint,
        IReadOnlyCollection<string> openBreachIds,
        IReadOnlyCollection<string> destroyedFixtureIds) =>
        AssembleBlueprintCore(blueprint, openBreachIds, destroyedFixtureIds, Array.Empty<string>(), isDieselLouvresOpen: false);

    private RaidMapDefinitionDto AssembleBlueprintCore(
        ParishBlueprintDto blueprint,
        IReadOnlyCollection<string> openBreachIds,
        IReadOnlyCollection<string> destroyedFixtureIds,
        IReadOnlyCollection<string> activeFloodlightPois,
        bool isDieselLouvresOpen)
    {
        var navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath)
            ?? throw new InvalidOperationException($"ParishSceneAssembler could not locate NavigationRegion3D at '{NavigationRegionPath}'.");

        ClearAssembledNodes();

        ParishGeometryPlan plan = ParishGeometryBuilder.BuildGeometryPlan(blueprint);
        _assembledPlan = plan;

        _activeSeed = blueprint.Seed;
        _chunkRoadSegments.Clear();
        BuildUnifiedGround(navigationRegion, plan.GroundSpec);
        BuildHouseShells(navigationRegion, plan.HouseBodies, plan.HouseRoofs);
        BuildHedges(navigationRegion, plan.Hedges, blueprint.Seed);

        IReadOnlyDictionary<string, string> chunkCatalog = BuildParishChunkSceneCatalog();
        var descriptors = new Dictionary<string, ChunkDescriptor>(StringComparer.Ordinal);
        PlaceChunk(navigationRegion, blueprint.WoodlandOb, chunkCatalog, descriptors, required: true);
        if (blueprint.Pois != null)
        {
            for (int i = 0; i < blueprint.Pois.Length; i++)
                PlaceChunk(navigationRegion, blueprint.Pois[i], chunkCatalog, descriptors, required: true);
        }
        PlaceChunk(navigationRegion, blueprint.RussianGarrison, chunkCatalog, descriptors, required: true);

        RuralRoadRibbonBuilder.ApplyRoadUniformsToGroundMaterial(
            _groundShaderMaterial, blueprint.Roads, blueprint.Bounds, _chunkRoadSegments);

        List<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> packedRoads =
            RuralRoadRibbonBuilder.PackGroundRoadSegments(blueprint.Roads, blueprint.Bounds, _chunkRoadSegments);
        Node3D groundClutter = GroundClutterScatterBuilder.BuildParishGroundClutter(
            navigationRegion, blueprint.Bounds, packedRoads, plan.HouseBodies, blueprint.Seed);
        navigationRegion.AddChild(groundClutter);
        _assembledNodes.Add(groundClutter);

        RaidMapDefinitionDto definition = ParishLayoutPlanner.Plan(blueprint, descriptors.Values);
        AssembledBlueprint = blueprint;
        AssembledMapDefinition = definition;

        ApplyPersistedFixtureStates(navigationRegion, openBreachIds);
        ApplyPersistedFixtureStates(navigationRegion, destroyedFixtureIds);
        ApplyParishWorldMutations(navigationRegion, blueprint, activeFloodlightPois, isDieselLouvresOpen);

        RaidSceneAssembler.EnsureUnifiedNavigationMesh(navigationRegion);
        if (navigationRegion.IsInsideTree())
            navigationRegion.BakeNavigationMesh(false);

        var cameraRig = GetNodeOrNull<IsometricCameraRig>(CameraRigPath);
        if (cameraRig != null)
        {
            cameraRig.ConfigureMapBounds(definition.Bounds);
            cameraRig.FocusOnSquadSpawns(definition.SquadSpawns, definition.BaseEntranceZone.Center);
        }
        var fogRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        if (fogRenderer != null)
        {
            fogRenderer.ConfigureParishPreExploredFog(true);
            fogRenderer.ConfigureMapBounds(definition.Bounds);
        }
        GetNodeOrNull<OccupationVisibilityController>(OccupationVisibilityControllerPath)?.RefreshOccupationPropRegistry();
        return definition;
    }

    public bool TryOpenBreachObstacle(string nodeId) =>
        RaidSceneAssembler.TryOpenBreachObstacleInRegion(GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath), nodeId);

    public Godot.Collections.Dictionary GetAssembledSummaryForTest()
    {
        var summary = new Godot.Collections.Dictionary();
        if (!AssembledBlueprint.HasValue || !AssembledMapDefinition.HasValue)
        {
            summary["has_definition"] = false;
            return summary;
        }

        ParishBlueprintDto bp = AssembledBlueprint.Value;
        RaidMapDefinitionDto def = AssembledMapDefinition.Value;
        summary["has_definition"] = true;
        summary["bounds_min"] = new Vector2(def.Bounds.MinX, def.Bounds.MinZ);
        summary["bounds_max"] = new Vector2(def.Bounds.MaxX, def.Bounds.MaxZ);
        summary["house_shell_count"] = _assembledPlan?.HouseBodies.Count ?? 0;
        summary["road_segment_count"] = _assembledPlan?.RoadSegments.Count ?? 0;
        summary["base_spawn"] = ToVector3(def.BaseEntranceZone.Center);
        summary["woodland_origin"] = ToVector3(bp.WoodlandOb.Origin);
        summary["garrison_origin"] = ToVector3(bp.RussianGarrison.Origin);
        summary["garrison_qrf_anchor"] = ToVector3(def.GarrisonQrfAnchor);
        summary["has_garrison_qrf_anchor"] = def.HasGarrisonQrfAnchor;

        Vector3 farmOrigin = Vector3.Zero, relayOrigin = Vector3.Zero, farmApproach = Vector3.Zero, relayApproach = Vector3.Zero;
        if (bp.Pois != null)
        {
            for (int i = 0; i < bp.Pois.Length; i++)
            {
                PlacedPoiDto poi = bp.Pois[i];
                Vec3 approach = RaidLayoutPlanner.TransformPoint(poi.Origin, poi.RotationDegrees, new Vec3(0.0f, 0.0f, 24.0f));
                if (string.Equals(poi.InstanceId, ParishIds.FarmsteadPoiInstanceId, StringComparison.Ordinal))
                {
                    farmOrigin = ToVector3(poi.Origin);
                    farmApproach = ToVector3(approach);
                }
                else if (string.Equals(poi.InstanceId, ParishIds.RoadsideRelayPoiInstanceId, StringComparison.Ordinal))
                {
                    relayOrigin = ToVector3(poi.Origin);
                    relayApproach = ToVector3(approach);
                }
            }
        }

        summary["farmstead_origin"] = farmOrigin;
        summary["relay_origin"] = relayOrigin;
        summary["farmstead_approach"] = farmApproach;
        summary["relay_approach"] = relayApproach;

        var houseAabbs = new Godot.Collections.Array();
        if (_assembledPlan != null)
        {
            for (int i = 0; i < _assembledPlan.HouseBodies.Count; i++)
            {
                MapBounds box = _assembledPlan.HouseBodies[i].FootprintAabb;
                houseAabbs.Add(new Rect2(box.MinX, box.MinZ, box.MaxX - box.MinX, box.MaxZ - box.MinZ));
            }
        }

        summary["house_aabbs"] = houseAabbs;
        return summary;
    }

    private void PlaceChunk(NavigationRegion3D navigationRegion, PlacedPoiDto placement, IReadOnlyDictionary<string, string> catalog, Dictionary<string, ChunkDescriptor> descriptors, bool required)
    {
        if (string.IsNullOrWhiteSpace(placement.ChunkId) || !catalog.TryGetValue(placement.ChunkId, out string scenePath))
        {
            if (required) throw new RaidLayoutValidationException($"ParishBlueprintDto references unregistered chunkId '{placement.ChunkId}'.");
            return;
        }

        var packedScene = ResourceLoader.Load<PackedScene>(scenePath) ?? throw new InvalidOperationException($"Failed to load chunk scene '{scenePath}'.");
        var chunkInstance = packedScene.Instantiate<Node3D>();
        string instanceId = string.IsNullOrWhiteSpace(placement.InstanceId) ? placement.ChunkId : placement.InstanceId;
        chunkInstance.Name = instanceId;
        chunkInstance.Position = ToVector3(placement.Origin);
        chunkInstance.RotationDegrees = new Vector3(0.0f, placement.RotationDegrees, 0.0f);

        SuppressChildGroundNodesRecursive(chunkInstance);
        RuralRoadRibbonBuilder.HideAndExtractChunkRoadVisuals(chunkInstance, chunkInstance.Transform, _chunkRoadSegments);
        NamespaceChunkMetadataRecursive(chunkInstance, instanceId);
        EnvironmentVisualAssets.ReplacePlaceholderTreesInHierarchy(chunkInstance, _activeSeed);
        CoverAndWallUpgrader.UpgradeWallsAndCoverInHierarchy(chunkInstance, _activeSeed);

        navigationRegion.AddChild(chunkInstance);
        _assembledNodes.Add(chunkInstance);

        if (!descriptors.ContainsKey(placement.ChunkId))
            descriptors[placement.ChunkId] = ChunkAnchorNode.ExtractChunkDescriptor(chunkInstance, scenePath);
    }

    private void BuildUnifiedGround(NavigationRegion3D navigationRegion, ParishPrimitiveSpec spec)
    {
        var groundBody = new StaticBody3D { Name = "GroundBody", CollisionLayer = TerrainCollisionLayer, CollisionMask = 0u, Position = ToVector3(spec.Center) };
        groundBody.SetMeta("no_building_occlusion", true);
        Material groundMat = EnvironmentVisualAssets.CreateWoodlandFloorMaterial();
        _groundShaderMaterial = groundMat as ShaderMaterial;
        groundBody.AddChild(new MeshInstance3D { Name = "TerrainMesh", Mesh = new PlaneMesh { Size = new Vector2(spec.WidthMeters, spec.DepthMeters), Material = groundMat } });
        groundBody.AddChild(new CollisionShape3D { Name = "CollisionShape3D", Position = new Vector3(0.0f, -0.5f, 0.0f), Shape = new BoxShape3D { Size = new Vector3(spec.WidthMeters, 1.0f, spec.DepthMeters) } });
        navigationRegion.AddChild(groundBody);
        _assembledNodes.Add(groundBody);
    }

    private void BuildHouseShells(NavigationRegion3D navigationRegion, IReadOnlyList<ParishPrimitiveSpec> bodies, IReadOnlyList<ParishPrimitiveSpec> roofs)
    {
        var shellsRoot = new Node3D { Name = "ParishBuaShells" };
        shellsRoot.SetMeta("chunk_id", "parish_bua_shells");
        Material wallMat = LoadOptionalMaterial("res://Assets/Environment/mat_uk_farm_stone.tres");
        Material roofMat = LoadOptionalMaterial("res://Assets/Environment/mat_uk_slate_roof.tres");

        for (int i = 0; i < bodies.Count; i++)
        {
            StaticBody3D houseBody = CreateExtrudedStaticBody(bodies[i], ObstacleCollisionLayer, "ShellWallsMesh", "ShellCollider", wallMat);
            if (i < roofs.Count)
            {
                ParishPrimitiveSpec roof = roofs[i];
                houseBody.AddChild(new MeshInstance3D { Name = "RoofVisual", Position = new Vector3(0.0f, roof.Center.Y, 0.0f), Mesh = new PrismMesh { LeftToRight = 0.5f, Size = new Vector3(roof.WidthMeters, roof.HeightMeters, roof.DepthMeters), Material = roofMat } });
            }
            shellsRoot.AddChild(houseBody);
        }

        navigationRegion.AddChild(shellsRoot);
        _assembledNodes.Add(shellsRoot);
    }

    private void BuildHedges(NavigationRegion3D navigationRegion, IReadOnlyList<ParishPrimitiveSpec> hedges, uint seed)
    {
        var hedgesRoot = new Node3D { Name = "ParishHedges" };
        hedgesRoot.SetMeta("no_building_occlusion", true);

        for (int i = 0; i < hedges.Count; i++)
        {
            StaticBody3D body = CoverAndWallUpgrader.CreateParishHedgeStaticBody(hedges[i], CoverCollisionLayer, seed);
            hedgesRoot.AddChild(body);
        }

        navigationRegion.AddChild(hedgesRoot);
        _assembledNodes.Add(hedgesRoot);
    }

    private static StaticBody3D CreateExtrudedStaticBody(ParishPrimitiveSpec spec, uint layer, string meshName, string colliderName, Material mat)
    {
        var body = new StaticBody3D { Name = spec.Id, CollisionLayer = layer, CollisionMask = 0u, Position = new Vector3(spec.Center.X, 0.0f, spec.Center.Z), RotationDegrees = new Vector3(0.0f, spec.RotationYDegrees, 0.0f) };
        ArrayMesh mesh = BuildArrayMeshFromTriangles(spec.TriangleVertices);
        if (mat != null && mesh.GetSurfaceCount() > 0) mesh.SurfaceSetMaterial(0, mat);

        body.AddChild(new MeshInstance3D { Name = meshName, Position = new Vector3(0.0f, spec.Center.Y, 0.0f), Mesh = mesh });
        body.AddChild(new CollisionShape3D { Name = colliderName, Position = new Vector3(0.0f, spec.Center.Y, 0.0f), Shape = new BoxShape3D { Size = new Vector3(spec.WidthMeters, spec.HeightMeters, spec.DepthMeters) } });
        return body;
    }

    private static ArrayMesh BuildArrayMeshFromTriangles(Vec3[] vertices)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i + 2 < vertices.Length; i += 3)
        {
            Vector3 a = ToVector3(vertices[i]), b = ToVector3(vertices[i + 1]), c = ToVector3(vertices[i + 2]);
            st.SetNormal((c - a).Cross(b - a).Normalized());
            st.SetUV(new Vector2(0.0f, 0.0f));
            st.AddVertex(a);
            st.SetUV(new Vector2(1.0f, 0.0f));
            st.AddVertex(b);
            st.SetUV(new Vector2(1.0f, 1.0f));
            st.AddVertex(c);
        }
        return st.Commit();
    }

    private static void SuppressChildGroundNodesRecursive(Node node)
    {
        if (ShouldSuppressChildGroundNode(node.Name.ToString())) { DisableGroundBodyRecursive(node); return; }
        foreach (Node child in node.GetChildren()) SuppressChildGroundNodesRecursive(child);
    }

    private static void DisableGroundBodyRecursive(Node node)
    {
        if (node is CollisionObject3D co) { co.CollisionLayer = 0u; co.CollisionMask = 0u; }
        else if (node is CollisionShape3D cs) cs.Disabled = true;
        else if (node is MeshInstance3D mesh) mesh.Visible = false;
        foreach (Node child in node.GetChildren()) DisableGroundBodyRecursive(child);
    }

    private static void NamespaceChunkMetadataRecursive(Node node, string instanceId)
    {
        if (node.HasMeta("breach_node_id"))
            node.SetMeta("breach_node_id", PrefixBreachNodeId(instanceId, node.GetMeta("breach_node_id").AsString()));
        if (node.HasMeta("occupation_id"))
            node.SetMeta("occupation_id", PrefixOccupationId(instanceId, node.GetMeta("occupation_id").AsString()));
        foreach (Node child in node.GetChildren()) NamespaceChunkMetadataRecursive(child, instanceId);
    }

    private static void ApplyPersistedFixtureStates(NavigationRegion3D navigationRegion, IReadOnlyCollection<string> fixtureIds)
    {
        if (navigationRegion == null || fixtureIds == null || fixtureIds.Count == 0) return;
        foreach (string id in fixtureIds)
        {
            if (!string.IsNullOrWhiteSpace(id))
                RaidSceneAssembler.OpenBreachObstaclesInRegionWithoutBake(navigationRegion, id.Trim());
        }
    }

    private void ClearAssembledNodes()
    {
        for (int i = 0; i < _assembledNodes.Count; i++)
        {
            Node node = _assembledNodes[i];
            if (node != null && GodotObject.IsInstanceValid(node)) { node.GetParent()?.RemoveChild(node); node.QueueFree(); }
        }
        _assembledNodes.Clear();
    }

    private static Material LoadOptionalMaterial(string path) => ResourceLoader.Exists(path) ? ResourceLoader.Load<Material>(path) : null;
    private static Vector3 ToVector3(Vec3 v) => new(v.X, v.Y, v.Z);
}
