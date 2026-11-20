using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Pure C# world anchor descriptor for a scene prop carrying <c>metadata/occupation_id</c>.
/// </summary>
public readonly struct OccupationPropAnchor
{
    public string Id { get; }
    public float X { get; }
    public float Z { get; }

    public OccupationPropAnchor(string id, float x, float z)
    {
        Id = id ?? string.Empty;
        X = x;
        Z = z;
    }
}

/// <summary>
/// Keeps parish <c>metadata/occupation_id</c> props hidden until their position enters live LOS
/// or <see cref="SimulationSnapshotDto.DiscoveredOccupationIds"/>, and records newly spotted IDs
/// into <see cref="SimulationHost"/> for multi-day persistence.
/// </summary>
public partial class OccupationVisibilityController : Node
{
    [Export] public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");
    [Export] public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");
    [Export] public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    private SimulationHost _simulationHost;
    private FogOfWarRenderer _fogOfWarRenderer;
    private NavigationRegion3D _navigationRegion;
    private readonly List<(string Id, Node3D Node)> _registeredProps = new();

    public int RegisteredPropCount => _registeredProps.Count;

    public static bool ShouldRevealParishOccupationItem(bool isParishMode, bool isLiveVisible, bool isAlreadyDiscovered) =>
        !isParishMode || isLiveVisible || isAlreadyDiscovered;

    public static HashSet<string> BuildDiscoveredSet(IReadOnlyCollection<string> discoveredOccupationIds)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (discoveredOccupationIds == null) return set;
        foreach (string id in discoveredOccupationIds)
        {
            if (!string.IsNullOrWhiteSpace(id)) set.Add(id.Trim());
        }

        return set;
    }

    public static string[] CollectNewlyDiscoveredOccupationIds(
        SimulationSnapshotDto snapshot,
        IReadOnlyList<OccupationPropAnchor> propAnchors,
        Func<float, float, bool> isLiveVisibleAt)
    {
        if (snapshot == null || isLiveVisibleAt == null) return Array.Empty<string>();

        HashSet<string> alreadyDiscovered = BuildDiscoveredSet(snapshot.DiscoveredOccupationIds);
        var newlyDiscovered = new List<string>();
        var pendingSet = new HashSet<string>(StringComparer.Ordinal);

        void TryAddIfSpotted(string rawId, float x, float z)
        {
            if (string.IsNullOrWhiteSpace(rawId)) return;
            string id = rawId.Trim();
            if (alreadyDiscovered.Contains(id) || pendingSet.Contains(id)) return;
            if (isLiveVisibleAt(x, z))
            {
                pendingSet.Add(id);
                newlyDiscovered.Add(id);
            }
        }

        if (propAnchors != null)
        {
            for (int i = 0; i < propAnchors.Count; i++)
            {
                OccupationPropAnchor anchor = propAnchors[i];
                TryAddIfSpotted(anchor.Id, anchor.X, anchor.Z);
            }
        }

        LootNodeSnapshotDto[] lootNodes = snapshot.LootNodes;
        if (lootNodes != null)
        {
            for (int i = 0; i < lootNodes.Length; i++)
            {
                LootNodeSnapshotDto node = lootNodes[i];
                if (node.Kind != LootNodeKind.Corpse && LootInteractablePresenter.ShouldDisplayLootNode(node))
                    TryAddIfSpotted(node.Id, node.Position.X, node.Position.Z);
            }
        }

        TacticalFixtureSnapshotDto[] fixtures = snapshot.TacticalFixtures;
        if (fixtures != null)
        {
            for (int i = 0; i < fixtures.Length; i++)
            {
                TacticalFixtureSnapshotDto fixture = fixtures[i];
                if (LootInteractablePresenter.ShouldDisplayTacticalFixture(fixture))
                    TryAddIfSpotted(fixture.Id, fixture.Position.X, fixture.Position.Z);
            }
        }

        return newlyDiscovered.Count == 0 ? Array.Empty<string>() : newlyDiscovered.ToArray();
    }

    public override void _Ready()
    {
        ResolveDependencies();
        RefreshOccupationPropRegistry();
        if (_simulationHost != null) _simulationHost.SnapshotChanged += OnSnapshotChanged;
        UpdateOccupationVisibility();
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null) _simulationHost.SnapshotChanged -= OnSnapshotChanged;
    }

    public override void _Process(double delta)
    {
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            UpdateOccupationVisibility();
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("OccupationVisibilityController._Process", t0);
        }
    }

    public void RefreshOccupationPropRegistry()
    {
        _registeredProps.Clear();
        ResolveDependencies();
        if (_navigationRegion != null) CollectOccupationPropsRecursive(_navigationRegion, _registeredProps);
    }

    private void OnSnapshotChanged() => UpdateOccupationVisibility();

    private void ResolveDependencies()
    {
        _simulationHost ??= GetNodeOrNull<SimulationHost>(SimulationHostPath) ?? GetNodeOrNull<SimulationHost>("../SimulationHost");
        _fogOfWarRenderer ??= GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath) ?? GetNodeOrNull<FogOfWarRenderer>("../FogOfWarRenderer");
        _navigationRegion ??= GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath) ?? GetNodeOrNull<NavigationRegion3D>("../NavigationRegion3D");
    }

    private static void CollectOccupationPropsRecursive(Node node, List<(string Id, Node3D Node)> target)
    {
        if (node is Node3D node3D && node3D.HasMeta("occupation_id"))
        {
            string occId = node3D.GetMeta("occupation_id").AsString();
            if (!string.IsNullOrWhiteSpace(occId)) target.Add((occId.Trim(), node3D));
        }

        foreach (Node child in node.GetChildren()) CollectOccupationPropsRecursive(child, target);
    }

    private void UpdateOccupationVisibility()
    {
        if (_simulationHost?.CurrentSnapshot is not SimulationSnapshotDto snapshot) return;

        bool isParish = _simulationHost.IsParishRaid;
        if (!isParish)
        {
            for (int i = 0; i < _registeredProps.Count; i++) SetPropNodeRevealed(_registeredProps[i].Node, true);
            return;
        }

        if (_fogOfWarRenderer == null) return;

        var anchors = new List<OccupationPropAnchor>(_registeredProps.Count);
        for (int i = 0; i < _registeredProps.Count; i++)
        {
            Node3D propNode = _registeredProps[i].Node;
            if (propNode != null && GodotObject.IsInstanceValid(propNode))
            {
                Vector3 pos = propNode.GlobalPosition;
                anchors.Add(new OccupationPropAnchor(_registeredProps[i].Id, pos.X, pos.Z));
            }
        }

        string[] newlySpotted = CollectNewlyDiscoveredOccupationIds(snapshot, anchors, (x, z) => _fogOfWarRenderer.IsVisibleAt(x, z));
        HashSet<string> discoveredSet = BuildDiscoveredSet(snapshot.DiscoveredOccupationIds);
        if (newlySpotted.Length > 0)
        {
            _simulationHost.RecordDiscoveredOccupationIds(newlySpotted);
            for (int i = 0; i < newlySpotted.Length; i++) discoveredSet.Add(newlySpotted[i]);
        }

        for (int i = 0; i < _registeredProps.Count; i++)
        {
            (string occId, Node3D propNode) = _registeredProps[i];
            if (propNode == null || !GodotObject.IsInstanceValid(propNode)) continue;
            Vector3 pos = propNode.GlobalPosition;
            bool liveVisible = _fogOfWarRenderer.IsVisibleAt(pos.X, pos.Z);
            SetPropNodeRevealed(propNode, ShouldRevealParishOccupationItem(true, liveVisible, discoveredSet.Contains(occId)));
        }
    }

    private static void SetPropNodeRevealed(Node3D propNode, bool revealed)
    {
        if (propNode == null || !GodotObject.IsInstanceValid(propNode)) return;
        bool isBreachOpened = propNode.HasMeta("breach_opened") && propNode.GetMeta("breach_opened").AsBool();
        propNode.Visible = revealed && !isBreachOpened;
        if (propNode.GetNodeOrNull<CollisionShape3D>("InteractBody/InteractShape") is CollisionShape3D interactShape)
            interactShape.Disabled = !revealed;
    }
}
