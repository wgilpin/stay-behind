using Godot;
using StayBehind.CoreBridge;

namespace StayBehind.Presentation;

/// <summary>
/// Tactical HUD overlay displaying pause, patrol-rout, and squad-wipe banners while keeping pointer input transparent.
/// </summary>
public partial class TacticalHud : CanvasLayer
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath PauseBannerPath { get; set; } = new("TopCenter/BannerStack/PauseBanner");

    [Export]
    public NodePath PatrolRoutedBannerPath { get; set; } = new("TopCenter/BannerStack/PatrolRoutedBanner");

    [Export]
    public NodePath SquadWipedBannerPath { get; set; } = new("TopCenter/BannerStack/SquadWipedBanner");

    private SimulationHost _simulationHost;
    private Control _pauseBanner;
    private Control _patrolRoutedBanner;
    private Control _squadWipedBanner;

    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;
    public bool IsPatrolRoutedBannerVisible => _patrolRoutedBanner != null && _patrolRoutedBanner.Visible;
    public bool IsSquadWipedBannerVisible => _squadWipedBanner != null && _squadWipedBanner.Visible;

    public override void _Ready()
    {
        _pauseBanner = GetNodeOrNull<Control>(PauseBannerPath);
        _patrolRoutedBanner = GetNodeOrNull<Control>(PatrolRoutedBannerPath);
        _squadWipedBanner = GetNodeOrNull<Control>(SquadWipedBannerPath);
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged += OnPauseChanged;
            _simulationHost.PatrolRouted += OnPatrolRouted;
            _simulationHost.SquadDefeated += OnSquadDefeated;
            var snapshot = _simulationHost.CurrentSnapshot;
            UpdatePauseBanner(_simulationHost.IsPaused);
            UpdateBanner(_patrolRoutedBanner, snapshot.IsPatrolRouted);
            UpdateBanner(_squadWipedBanner, snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Defeat);
        }
        else
        {
            UpdatePauseBanner(false);
            UpdateBanner(_patrolRoutedBanner, false);
            UpdateBanner(_squadWipedBanner, false);
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged -= OnPauseChanged;
            _simulationHost.PatrolRouted -= OnPatrolRouted;
            _simulationHost.SquadDefeated -= OnSquadDefeated;
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        UpdatePauseBanner(isPaused);
    }

    private void OnPatrolRouted()
    {
        UpdateBanner(_patrolRoutedBanner, true);
    }

    private void OnSquadDefeated()
    {
        UpdateBanner(_squadWipedBanner, true);
    }

    private void UpdatePauseBanner(bool isPaused)
    {
        UpdateBanner(_pauseBanner, isPaused);
    }

    private static void UpdateBanner(Control banner, bool visible)
    {
        if (banner != null)
        {
            banner.Visible = visible;
        }
    }
}
