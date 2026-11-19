using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Renders non-empty containers and comms relays with label-appropriate realistic 3D props and
/// downed-patrol corpses as layer-32 interactable colliders/labels (leaving the downed patrol rig clear),
/// tagging each collider with metadata/loot_node_id.
/// </summary>
public partial class LootInteractablePresenter : Node3D
{
    public const uint InteractablesCollisionLayer = 32u;

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    private SimulationHost _simulationHost;
    private FogOfWarRenderer _fogOfWarRenderer;
    private readonly Dictionary<string, Node3D> _lootNodes = new();
    private readonly Dictionary<string, Node3D> _fixtureNodes = new();
    private StandardMaterial3D _relayLockedMaterial;
    private StandardMaterial3D _relayReadyMaterial;
    private StandardMaterial3D _relayRiggedMaterial;

    public int ActiveNodeCount => _lootNodes.Count + _fixtureNodes.Count;

    public static bool ShouldDisplayTacticalFixture(TacticalFixtureSnapshotDto fixture)
    {
        if (fixture.Kind == TacticalFixtureKind.WireFenceBreach ||
            fixture.Kind == TacticalFixtureKind.LockedDoorBreach)
        {
            return fixture.IsLocked && fixture.State == TacticalFixtureStateKind.Locked;
        }

        if (fixture.Kind == TacticalFixtureKind.ExteriorPe8Target ||
            fixture.Kind == TacticalFixtureKind.InteriorThermiteTarget)
        {
            return fixture.State == TacticalFixtureStateKind.Intact;
        }

        return false;
    }

    public static bool ShouldDisplayTacticalFixtureInParish(
        TacticalFixtureSnapshotDto fixture,
        bool isParishMode,
        bool isLiveVisible,
        IReadOnlyCollection<string> discoveredOccupationIds)
    {
        if (!ShouldDisplayTacticalFixture(fixture))
        {
            return false;
        }

        if (!isParishMode)
        {
            return true;
        }

        bool isDiscovered = IsIdDiscovered(fixture.Id, discoveredOccupationIds);
        return OccupationVisibilityController.ShouldRevealParishOccupationItem(true, isLiveVisible, isDiscovered);
    }

    public static string FormatTacticalFixtureLabelText(TacticalFixtureSnapshotDto fixture)
    {
        if (!ShouldDisplayTacticalFixture(fixture))
        {
            return "";
        }

        return fixture.Kind switch
        {
            TacticalFixtureKind.LockedDoorBreach => "[PRY DOOR]",
            TacticalFixtureKind.WireFenceBreach => "[CUT WIRE]",
            TacticalFixtureKind.InteriorThermiteTarget => "[BURN WITH THERMITE]",
            TacticalFixtureKind.ExteriorPe8Target => "[PLANT PE8]",
            _ => ""
        };
    }

    public static bool ShouldDisplayLootNode(LootNodeSnapshotDto nodeDto)
    {
        return nodeDto.Kind == LootNodeKind.CommsRelay
               || (nodeDto.Contents != null && nodeDto.Contents.Length > 0)
               || (nodeDto.Kind == LootNodeKind.Corpse
                   && !nodeDto.IsCorpseDiscovered
                   && nodeDto.CheckInRemainingSeconds > 0.0f);
    }

    public static bool ShouldDisplayLootNodeInParish(
        LootNodeSnapshotDto nodeDto,
        bool isParishMode,
        bool isLiveVisible,
        IReadOnlyCollection<string> discoveredOccupationIds)
    {
        if (!ShouldDisplayLootNode(nodeDto))
        {
            return false;
        }

        if (!isParishMode)
        {
            return true;
        }

        if (nodeDto.Kind == LootNodeKind.Corpse)
        {
            return isLiveVisible;
        }

        bool isDiscovered = IsIdDiscovered(nodeDto.Id, discoveredOccupationIds);
        return OccupationVisibilityController.ShouldRevealParishOccupationItem(true, isLiveVisible, isDiscovered);
    }

    private static bool IsIdDiscovered(string nodeId, IReadOnlyCollection<string> discoveredOccupationIds)
    {
        if (string.IsNullOrWhiteSpace(nodeId) || discoveredOccupationIds == null || discoveredOccupationIds.Count == 0)
        {
            return false;
        }

        if (discoveredOccupationIds is HashSet<string> set)
        {
            return set.Contains(nodeId);
        }

        foreach (string id in discoveredOccupationIds)
        {
            if (string.Equals(id, nodeId, System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static bool ShouldBuildMarkerMesh(LootNodeKind kind)
    {
        return kind != LootNodeKind.Corpse;
    }

    public static string FormatLootNodeLabelText(LootNodeSnapshotDto nodeDto, SimulationSnapshotDto snapshot)
    {
        if (nodeDto.Kind == LootNodeKind.CommsRelay)
        {
            if (snapshot != null && snapshot.IsRelayRigged)
            {
                return "[RIGGED — EXTRACT!]";
            }

            if (snapshot != null && snapshot.CanRigRelay)
            {
                return "[PLANT PE8 / THERMITE]";
            }

            return "[NEED PE8 OR THERMITE]";
        }

        int count = nodeDto.Contents != null ? nodeDto.Contents.Length : 0;
        if (nodeDto.Kind == LootNodeKind.Corpse && !nodeDto.IsCorpseDiscovered)
        {
            string checkInSuffix = nodeDto.CheckInRemainingSeconds > 0.0f
                ? $" [UNDISCOVERED | CHK {Mathf.CeilToInt(nodeDto.CheckInRemainingSeconds)}s]"
                : " [UNDISCOVERED]";
            return $"{nodeDto.Label} [{count}]{checkInSuffix}";
        }

        return $"{nodeDto.Label} [{count}]";
    }

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath)
                          ?? GetNodeOrNull<SimulationHost>("../SimulationHost");
        _fogOfWarRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath)
                            ?? GetNodeOrNull<FogOfWarRenderer>("../FogOfWarRenderer");
        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            if (_simulationHost.CurrentSnapshot != null)
            {
                Present(_simulationHost.CurrentSnapshot);
            }
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            Present(_simulationHost.CurrentSnapshot);
        }
    }

    public void Present(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        EnsureMaterials();
        _fogOfWarRenderer ??= GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath)
                              ?? GetNodeOrNull<FogOfWarRenderer>("../FogOfWarRenderer");
        bool isParishMode = _simulationHost != null && _simulationHost.IsParishRaid;
        HashSet<string> discoveredIds = isParishMode
            ? OccupationVisibilityController.BuildDiscoveredSet(snapshot.DiscoveredOccupationIds)
            : null;

        var activeIds = new HashSet<string>();
        var nodes = snapshot.LootNodes ?? System.Array.Empty<LootNodeSnapshotDto>();
        for (int i = 0; i < nodes.Length; i++)
        {
            var nodeDto = nodes[i];
            bool isLiveVisible = !isParishMode || _fogOfWarRenderer == null || _fogOfWarRenderer.IsVisibleAt(nodeDto.Position.X, nodeDto.Position.Z);
            if (!ShouldDisplayLootNodeInParish(nodeDto, isParishMode, isLiveVisible, discoveredIds))
            {
                continue;
            }

            activeIds.Add(nodeDto.Id);
            if (!_lootNodes.TryGetValue(nodeDto.Id, out var visualRoot))
            {
                visualRoot = BuildLootNodeVisual(nodeDto);
                _lootNodes[nodeDto.Id] = visualRoot;
                AddChild(visualRoot);
            }

            visualRoot.Visible = true;
            visualRoot.GlobalPosition = new Vector3(
                nodeDto.Position.X,
                SampleGroundY(nodeDto.Position.X, nodeDto.Position.Z, nodeDto.Position.Y),
                nodeDto.Position.Z);

            if (nodeDto.Kind == LootNodeKind.CommsRelay
                && (visualRoot.GetNodeOrNull<MeshInstance3D>("PropVisual/MarkerMesh")
                    ?? visualRoot.GetNodeOrNull<MeshInstance3D>("MarkerMesh")) is MeshInstance3D relayMesh)
            {
                relayMesh.MaterialOverride = snapshot.IsRelayRigged
                    ? _relayRiggedMaterial
                    : (snapshot.CanRigRelay ? _relayReadyMaterial : _relayLockedMaterial);
            }

            if (visualRoot.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
            {
                label.Text = FormatLootNodeLabelText(nodeDto, snapshot);
                if (nodeDto.Kind == LootNodeKind.CommsRelay)
                {
                    label.Modulate = snapshot.IsRelayRigged
                        ? new Color(0.55f, 0.96f, 0.62f)
                        : (snapshot.CanRigRelay ? new Color(0.98f, 0.78f, 0.30f) : new Color(0.92f, 0.45f, 0.42f));
                }
                else if (nodeDto.Kind == LootNodeKind.Corpse)
                {
                    label.Modulate = !nodeDto.IsCorpseDiscovered
                        ? new Color(0.96f, 0.84f, 0.42f)
                        : new Color(0.95f, 0.65f, 0.55f);
                }
            }
        }

        var staleIds = new List<string>();
        foreach (var kv in _lootNodes)
        {
            if (!activeIds.Contains(kv.Key))
            {
                staleIds.Add(kv.Key);
            }
        }

        for (int i = 0; i < staleIds.Count; i++)
        {
            string id = staleIds[i];
            if (_lootNodes.TryGetValue(id, out var node))
            {
                DisableInteractBodyImmediate(node);
                node.Visible = false;
                node.QueueFree();
                _lootNodes.Remove(id);
            }
        }

        PresentTacticalFixtures(snapshot, isParishMode, discoveredIds);
    }

    private void PresentTacticalFixtures(SimulationSnapshotDto snapshot, bool isParishMode, HashSet<string> discoveredIds)
    {
        var activeFixtureIds = new HashSet<string>();
        var fixtures = snapshot.TacticalFixtures ?? System.Array.Empty<TacticalFixtureSnapshotDto>();
        for (int i = 0; i < fixtures.Length; i++)
        {
            var fixture = fixtures[i];
            bool isLiveVisible = !isParishMode || _fogOfWarRenderer == null || _fogOfWarRenderer.IsVisibleAt(fixture.Position.X, fixture.Position.Z);
            if (!ShouldDisplayTacticalFixtureInParish(fixture, isParishMode, isLiveVisible, discoveredIds))
            {
                continue;
            }

            activeFixtureIds.Add(fixture.Id);
            if (!_fixtureNodes.TryGetValue(fixture.Id, out var visualRoot))
            {
                visualRoot = BuildTacticalFixtureVisual(fixture);
                _fixtureNodes[fixture.Id] = visualRoot;
                AddChild(visualRoot);
            }

            visualRoot.Visible = true;
            visualRoot.GlobalPosition = new Vector3(
                fixture.Position.X,
                SampleGroundY(fixture.Position.X, fixture.Position.Z, fixture.Position.Y),
                fixture.Position.Z);

            if (visualRoot.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
            {
                label.Text = FormatTacticalFixtureLabelText(fixture);
            }
        }

        var staleFixtureIds = new List<string>();
        foreach (var kv in _fixtureNodes)
        {
            if (!activeFixtureIds.Contains(kv.Key))
            {
                staleFixtureIds.Add(kv.Key);
            }
        }

        for (int i = 0; i < staleFixtureIds.Count; i++)
        {
            string id = staleFixtureIds[i];
            if (_fixtureNodes.TryGetValue(id, out var node))
            {
                DisableInteractBodyImmediate(node);
                node.Visible = false;
                node.QueueFree();
                _fixtureNodes.Remove(id);
            }
        }
    }

    private static void DisableInteractBodyImmediate(Node3D fixtureRoot)
    {
        if (fixtureRoot.GetNodeOrNull<StaticBody3D>("InteractBody") is StaticBody3D body)
        {
            body.CollisionLayer = 0u;
            if (body.GetNodeOrNull<CollisionShape3D>("InteractShape") is CollisionShape3D shape)
            {
                shape.Disabled = true;
            }
        }
    }

    private Node3D BuildTacticalFixtureVisual(TacticalFixtureSnapshotDto fixture)
    {
        var root = new Node3D { Name = fixture.Id };

        var body = new StaticBody3D
        {
            Name = "InteractBody",
            CollisionLayer = InteractablesCollisionLayer,
            CollisionMask = 0u
        };
        body.SetMeta("loot_node_id", fixture.Id);
        root.AddChild(body);

        var collider = new CollisionShape3D
        {
            Name = "InteractShape",
            Position = new Vector3(0.0f, 0.68f, 0.0f),
            Shape = new CylinderShape3D
            {
                Radius = 0.68f,
                Height = 1.36f
            }
        };
        body.AddChild(collider);

        root.AddChild(BuildTacticalFixturePropVisual(fixture));

        var label = new Label3D
        {
            Name = "Label3D",
            Position = new Vector3(0.0f, 1.38f, 0.0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 14,
            Modulate = fixture.Kind == TacticalFixtureKind.LockedDoorBreach
                ? new Color(0.96f, 0.68f, 0.30f)
                : new Color(0.94f, 0.86f, 0.34f),
            Text = FormatTacticalFixtureLabelText(fixture)
        };
        root.AddChild(label);

        return root;
    }

    private void EnsureMaterials()
    {
        _relayLockedMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.78f, 0.24f, 0.22f),
            Roughness = 0.42f,
            EmissionEnabled = true,
            Emission = new Color(0.65f, 0.14f, 0.12f),
            EmissionEnergyMultiplier = 0.85f
        };
        _relayReadyMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.65f, 0.18f),
            Roughness = 0.35f,
            EmissionEnabled = true,
            Emission = new Color(0.85f, 0.52f, 0.10f),
            EmissionEnergyMultiplier = 0.95f
        };
        _relayRiggedMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.86f, 0.45f),
            Roughness = 0.35f,
            EmissionEnabled = true,
            Emission = new Color(0.20f, 0.78f, 0.35f),
            EmissionEnergyMultiplier = 1.05f
        };
    }

    private static CylinderMesh CreateRelayBeaconMesh()
    {
        return new CylinderMesh
        {
            TopRadius = 0.11f,
            BottomRadius = 0.13f,
            Height = 0.20f,
            RadialSegments = 14
        };
    }

    private Node3D BuildLootNodeVisual(LootNodeSnapshotDto dto)
    {
        var root = new Node3D { Name = dto.Id };

        var body = new StaticBody3D
        {
            Name = "InteractBody",
            CollisionLayer = InteractablesCollisionLayer,
            CollisionMask = 0u
        };
        body.SetMeta("loot_node_id", dto.Id);
        root.AddChild(body);

        bool isRelay = dto.Kind == LootNodeKind.CommsRelay;
        var collider = new CollisionShape3D
        {
            Name = "InteractShape",
            Position = new Vector3(0.0f, isRelay ? 0.65f : 0.50f, 0.0f),
            Shape = new CylinderShape3D
            {
                Radius = isRelay ? 0.72f : 0.58f,
                Height = isRelay ? 1.30f : 1.00f
            }
        };
        body.AddChild(collider);

        if (ShouldBuildMarkerMesh(dto.Kind))
        {
            root.AddChild(BuildLootPropVisual(dto));
        }

        var propKind = ResolveContainerPropKind(dto.Id, dto.Label, dto.Kind);
        var label = new Label3D
        {
            Name = "Label3D",
            Position = new Vector3(0.0f, ResolveLabelHeight(propKind), 0.0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 14,
            Modulate = dto.Kind == LootNodeKind.Corpse
                ? new Color(0.95f, 0.65f, 0.55f)
                : new Color(0.95f, 0.90f, 0.55f),
            Text = FormatLootNodeLabelText(dto, null)
        };
        root.AddChild(label);

        return root;
    }

    private float SampleGroundY(float x, float z, float fallbackY)
    {
        if (!IsInsideTree())
        {
            return fallbackY;
        }

        var world = GetWorld3D();
        if (world == null)
        {
            return fallbackY;
        }

        var spaceState = world.DirectSpaceState;
        if (spaceState == null)
        {
            return fallbackY;
        }

        var query = PhysicsRayQueryParameters3D.Create(
            new Vector3(x, 20.0f, z),
            new Vector3(x, -20.0f, z),
            1u);
        var hit = spaceState.IntersectRay(query);
        if (hit.Count > 0 && hit.TryGetValue("position", out var posVariant))
        {
            return posVariant.AsVector3().Y;
        }

        return fallbackY;
    }
}
