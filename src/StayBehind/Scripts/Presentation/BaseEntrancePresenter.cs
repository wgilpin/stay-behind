using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;

namespace StayBehind.Presentation;

/// <summary>
/// Renders the woodland base extraction perimeter marker, world label, and layer-32 interactable
/// collider whenever the active simulation snapshot exposes a woodland BaseEntranceZone.
/// </summary>
public partial class BaseEntrancePresenter : Node3D
{
    public const uint InteractablesCollisionLayer = 32u;
    public const string MarkerLabelText = "WOODLAND BASE [E / RMB]";

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    private SimulationHost _simulationHost;
    private Node3D _markerRoot;
    private StaticBody3D _interactBody;
    private CollisionShape3D _interactShape;
    private TorusMesh _perimeterMesh;
    private Label3D _label;
    private float _lastRadius = -1.0f;

    public bool IsEntranceVisible => _markerRoot != null && _markerRoot.Visible;

    public static bool ShouldDisplayEntrance(SimulationSnapshotDto snapshot)
    {
        return snapshot != null && snapshot.HasBaseEntrance;
    }

    public static string FormatEntranceLabelText(SimulationSnapshotDto snapshot)
    {
        return MarkerLabelText;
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
        if (!ShouldDisplayEntrance(snapshot))
        {
            SetHiddenState();
            return;
        }

        BaseEntranceZone zone = snapshot.BaseEntranceZone;
        float radius = zone.Radius > 0.25f ? zone.Radius : 4.5f;
        EnsureMarkerVisual(radius);

        if (Mathf.Abs(_lastRadius - radius) > 0.01f && _perimeterMesh != null)
        {
            _perimeterMesh.InnerRadius = Mathf.Max(0.8f, radius - 0.14f);
            _perimeterMesh.OuterRadius = Mathf.Max(0.95f, radius);
            _lastRadius = radius;
        }

        float groundY = IsInsideTree() && GetWorld3D()?.DirectSpaceState is { } spaceState
            ? SpatialSensorService.SampleTerrainHeight(spaceState, zone.Center.X, zone.Center.Z)
            : zone.Center.Y;

        _markerRoot.Visible = true;
        _markerRoot.GlobalPosition = new Vector3(zone.Center.X, groundY, zone.Center.Z);
        _interactBody.CollisionLayer = InteractablesCollisionLayer;
        _interactShape.Disabled = false;
        _label.Text = FormatEntranceLabelText(snapshot);
    }

    private void SetHiddenState()
    {
        if (_markerRoot != null)
        {
            _markerRoot.Visible = false;
        }

        if (_interactShape != null)
        {
            _interactShape.Disabled = true;
        }

        if (_interactBody != null)
        {
            _interactBody.CollisionLayer = 0u;
        }
    }

    private void EnsureMarkerVisual(float radius)
    {
        if (_markerRoot != null)
        {
            return;
        }

        _markerRoot = new Node3D { Name = "BaseEntranceMarker" };

        _interactBody = new StaticBody3D
        {
            Name = "InteractBody",
            CollisionLayer = InteractablesCollisionLayer,
            CollisionMask = 0u
        };
        _interactBody.SetMeta("base_entrance", true);
        _markerRoot.AddChild(_interactBody);

        _interactShape = new CollisionShape3D
        {
            Name = "InteractShape",
            Position = new Vector3(0.0f, 0.80f, 0.0f),
            Shape = new CylinderShape3D { Radius = 1.15f, Height = 1.60f }
        };
        _interactBody.AddChild(_interactShape);

        var timberMat = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.24f, 0.16f), Roughness = 0.85f };
        var pennantMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.56f, 0.72f, 0.36f),
            Roughness = 0.62f,
            EmissionEnabled = true,
            Emission = new Color(0.28f, 0.42f, 0.18f),
            EmissionEnergyMultiplier = 0.45f
        };
        var ringMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.58f, 0.78f, 0.42f, 0.72f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.55f,
            EmissionEnabled = true,
            Emission = new Color(0.34f, 0.54f, 0.24f),
            EmissionEnergyMultiplier = 0.42f
        };

        _perimeterMesh = new TorusMesh
        {
            InnerRadius = Mathf.Max(0.8f, radius - 0.14f),
            OuterRadius = Mathf.Max(0.95f, radius),
            Rings = 32,
            RingSegments = 8
        };
        _lastRadius = radius;

        _markerRoot.AddChild(new MeshInstance3D
        {
            Name = "PerimeterRing",
            Position = new Vector3(0.0f, 0.04f, 0.0f),
            Mesh = _perimeterMesh,
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _markerRoot.AddChild(new MeshInstance3D
        {
            Name = "MarkerPost",
            Position = new Vector3(0.0f, 0.775f, 0.0f),
            Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 1.55f, RadialSegments = 10 },
            MaterialOverride = timberMat
        });

        _markerRoot.AddChild(new MeshInstance3D
        {
            Name = "MarkerBeaconCap",
            Position = new Vector3(0.0f, 1.60f, 0.0f),
            Mesh = new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.12f, Height = 0.16f, RadialSegments = 12 },
            MaterialOverride = pennantMat
        });

        _markerRoot.AddChild(new MeshInstance3D
        {
            Name = "MarkerPennant",
            Position = new Vector3(0.24f, 1.36f, 0.0f),
            RotationDegrees = new Vector3(0.0f, 0.0f, -90.0f),
            Mesh = new PrismMesh { LeftToRight = 0.5f, Size = new Vector3(0.26f, 0.44f, 0.04f) },
            MaterialOverride = pennantMat
        });

        _label = new Label3D
        {
            Name = "Label3D",
            Position = new Vector3(0.0f, 2.05f, 0.0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 16,
            Modulate = new Color(0.84f, 0.96f, 0.72f),
            Text = MarkerLabelText
        };
        _markerRoot.AddChild(_label);

        AddChild(_markerRoot);
    }
}
