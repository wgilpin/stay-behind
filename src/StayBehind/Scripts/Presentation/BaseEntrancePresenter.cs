using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;

namespace StayBehind.Presentation;

/// <summary>
/// Renders the woodland hideout 1.5m hinged grass-topped shaft hatch, world label, and layer-32
/// interactable collider whenever the active simulation snapshot exposes a woodland BaseEntranceZone.
/// </summary>
public partial class BaseEntrancePresenter : Node3D
{
    public const uint InteractablesCollisionLayer = 32u;
    public const string BaseEntranceMetaKey = "base_entrance";
    public const string MarkerLabelText = "WOODLAND BASE [E / RMB]";

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    private SimulationHost _simulationHost;
    private Node3D _markerRoot;
    private StaticBody3D _interactBody;
    private CollisionShape3D _interactShape;
    private Node3D _hatchHingePivot;
    private Label3D _label;
    private float _hatchOpenFraction;

    public bool IsEntranceVisible => _markerRoot != null && _markerRoot.Visible;
    public float CurrentHatchOpenFraction => _hatchOpenFraction;
    public float CurrentHatchAngleDegrees => ComputeHingePitchDegrees(_hatchOpenFraction);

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
        EnsureMarkerVisual();

        float groundY = IsInsideTree() && GetWorld3D()?.DirectSpaceState is { } spaceState
            ? SpatialSensorService.SampleTerrainHeight(spaceState, zone.Center.X, zone.Center.Z)
            : zone.Center.Y;

        _markerRoot.Visible = true;
        _markerRoot.GlobalPosition = new Vector3(zone.Center.X, groundY, zone.Center.Z);
        _interactBody.CollisionLayer = InteractablesCollisionLayer;
        _interactShape.Disabled = false;
        _label.Text = FormatEntranceLabelText(snapshot);
        ApplyHatchPitch();
    }

    public bool TryGetHatchWorldCenter(out Vector3 center)
    {
        if (_markerRoot != null)
        {
            center = _markerRoot.GlobalPosition;
            return true;
        }

        var snapshot = _simulationHost?.CurrentSnapshot;
        if (ShouldDisplayEntrance(snapshot))
        {
            var zoneCenter = snapshot.BaseEntranceZone.Center;
            float groundY = IsInsideTree() && GetWorld3D()?.DirectSpaceState is { } spaceState
                ? SpatialSensorService.SampleTerrainHeight(spaceState, zoneCenter.X, zoneCenter.Z)
                : zoneCenter.Y;
            center = new Vector3(zoneCenter.X, groundY, zoneCenter.Z);
            return true;
        }

        center = Vector3.Zero;
        return false;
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
}
