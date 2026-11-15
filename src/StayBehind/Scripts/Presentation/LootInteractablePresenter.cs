using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Renders non-empty farmstead containers and downed-patrol corpses as layer-32 interactables
/// using CylinderMesh markers, tagging each collider with metadata/loot_node_id.
/// </summary>
public partial class LootInteractablePresenter : Node3D
{
    public const uint InteractablesCollisionLayer = 32u;

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    private SimulationHost _simulationHost;
    private readonly Dictionary<string, Node3D> _lootNodes = new();
    private StandardMaterial3D _containerMaterial;
    private StandardMaterial3D _corpseMaterial;
    private StandardMaterial3D _relayLockedMaterial;
    private StandardMaterial3D _relayReadyMaterial;
    private StandardMaterial3D _relayRiggedMaterial;

    public int ActiveNodeCount => _lootNodes.Count;

    public static bool ShouldDisplayLootNode(LootNodeSnapshotDto nodeDto)
    {
        return nodeDto.Kind == LootNodeKind.CommsRelay
               || (nodeDto.Contents != null && nodeDto.Contents.Length > 0);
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
                return "[RIG CHARGES]";
            }

            return "[LOCKED: NEED DEMO+CODES]";
        }

        int count = nodeDto.Contents != null ? nodeDto.Contents.Length : 0;
        return $"{nodeDto.Label} [{count}]";
    }

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath)
                          ?? GetNodeOrNull<SimulationHost>("../SimulationHost");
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

        var activeIds = new HashSet<string>();
        var nodes = snapshot.LootNodes ?? System.Array.Empty<LootNodeSnapshotDto>();
        for (int i = 0; i < nodes.Length; i++)
        {
            var nodeDto = nodes[i];
            if (!ShouldDisplayLootNode(nodeDto))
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
                && visualRoot.GetNodeOrNull<MeshInstance3D>("MarkerMesh") is MeshInstance3D relayMesh)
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
                node.QueueFree();
                _lootNodes.Remove(id);
            }
        }
    }

    private void EnsureMaterials()
    {
        _containerMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.62f, 0.28f),
            Roughness = 0.72f
        };
        _corpseMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.58f, 0.24f, 0.22f),
            Roughness = 0.85f
        };
        _relayLockedMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.75f, 0.26f, 0.24f),
            Roughness = 0.60f
        };
        _relayReadyMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.65f, 0.18f),
            Roughness = 0.45f
        };
        _relayRiggedMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.86f, 0.45f),
            Roughness = 0.45f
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
            Position = new Vector3(0.0f, isRelay ? 0.60f : 0.45f, 0.0f),
            Shape = new CylinderShape3D
            {
                Radius = isRelay ? 0.70f : 0.55f,
                Height = isRelay ? 1.20f : 0.90f
            }
        };
        body.AddChild(collider);

        var mesh = new MeshInstance3D
        {
            Name = "MarkerMesh",
            Position = new Vector3(0.0f, dto.Kind == LootNodeKind.Corpse ? 0.16f : (isRelay ? 0.55f : 0.28f), 0.0f),
            Mesh = new CylinderMesh
            {
                TopRadius = dto.Kind == LootNodeKind.Corpse ? 0.40f : (isRelay ? 0.38f : 0.32f),
                BottomRadius = dto.Kind == LootNodeKind.Corpse ? 0.44f : (isRelay ? 0.46f : 0.38f),
                Height = dto.Kind == LootNodeKind.Corpse ? 0.28f : (isRelay ? 1.10f : 0.56f),
                RadialSegments = 12
            },
            MaterialOverride = dto.Kind == LootNodeKind.Corpse
                ? _corpseMaterial
                : (isRelay ? _relayLockedMaterial : _containerMaterial)
        };
        root.AddChild(mesh);

        var label = new Label3D
        {
            Name = "Label3D",
            Position = new Vector3(0.0f, isRelay ? 1.45f : 1.05f, 0.0f),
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
