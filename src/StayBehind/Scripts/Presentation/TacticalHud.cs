using Godot;
using StayBehind.CoreBridge;

namespace StayBehind.Presentation;

/// <summary>
/// Tactical HUD overlay displaying the Spacebar pause banner while keeping pointer input transparent.
/// </summary>
public partial class TacticalHud : CanvasLayer
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath PauseBannerPath { get; set; } = new("TopCenter/PauseBanner");

    private SimulationHost _simulationHost;
    private Control _pauseBanner;

    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;

    public override void _Ready()
    {
        _pauseBanner = GetNodeOrNull<Control>(PauseBannerPath);
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged += OnPauseChanged;
            UpdatePauseBanner(_simulationHost.IsPaused);
        }
        else
        {
            UpdatePauseBanner(false);
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged -= OnPauseChanged;
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        UpdatePauseBanner(isPaused);
    }

    private void UpdatePauseBanner(bool isPaused)
    {
        if (_pauseBanner != null)
        {
            _pauseBanner.Visible = isPaused;
        }
    }
}
