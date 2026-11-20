using Godot;

namespace StayBehind.Presentation;

/// <summary>
/// Toggles an outbuilding's cutaway roof mesh when living squad soldiers enter or exit
/// the InteriorCutawayArea volume.
/// </summary>
public partial class RoofCutawayController : Area3D
{
    [Export]
    public NodePath RoofVisualPath { get; set; } = new("../RoofVisual");

    [Export]
    public NodePath WallsBodyPath { get; set; } = new("../WallsBody");

    private Node3D _roofVisual;
    private StaticBody3D _wallsBody;

    public bool IsRoofHidden => _roofVisual != null && !_roofVisual.Visible;

    public override void _Ready()
    {
        _roofVisual = GetNodeOrNull<Node3D>(RoofVisualPath);
        _wallsBody = GetNodeOrNull<StaticBody3D>(WallsBodyPath);
        _wallsBody?.SetMeta("cutaway_building", true);
        AreaEntered += OnAreaEntered;
        AreaExited += OnAreaExited;
        RefreshRoofVisibility();
    }

    public override void _PhysicsProcess(double delta)
    {
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            RefreshRoofVisibility();
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("RoofCutawayController._PhysicsProcess", t0);
        }
    }

    private void OnAreaEntered(Area3D area)
    {
        RefreshRoofVisibility(enteringArea: area);
    }

    private void OnAreaExited(Area3D area)
    {
        RefreshRoofVisibility(exitingArea: area);
    }

    private void RefreshRoofVisibility(Area3D enteringArea = null, Area3D exitingArea = null)
    {
        if (_roofVisual == null)
        {
            return;
        }

        bool hasLivingSoldierInside =
            enteringArea != null &&
            enteringArea != exitingArea &&
            IsLivingSoldierPresence(enteringArea);

        if (!hasLivingSoldierInside)
        {
            var overlapping = GetOverlappingAreas();
            for (int i = 0; i < overlapping.Count; i++)
            {
                var area = overlapping[i];
                if (area != exitingArea && IsLivingSoldierPresence(area))
                {
                    hasLivingSoldierInside = true;
                    break;
                }
            }
        }

        _roofVisual.Visible = !hasLivingSoldierInside;
        _wallsBody?.SetMeta("cutaway_active", hasLivingSoldierInside);
    }

    private static bool IsLivingSoldierPresence(Area3D area)
    {
        if (area == null || !IsInstanceValid(area) || !area.Monitorable)
        {
            return false;
        }

        if (area.GetNodeOrNull<CollisionShape3D>("PresenceShape") is CollisionShape3D presenceShape)
        {
            return !presenceShape.Disabled;
        }

        return true;
    }
}
