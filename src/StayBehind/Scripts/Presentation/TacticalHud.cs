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

    [Export]
    public NodePath BergenStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/BergenStatusLabel");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/FirstAidLabel");

    private SimulationHost _simulationHost;
    private Control _pauseBanner;
    private Control _patrolRoutedBanner;
    private Control _squadWipedBanner;
    private Label _bergenStatusLabel;
    private Label _firstAidLabel;

    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;
    public bool IsPatrolRoutedBannerVisible => _patrolRoutedBanner != null && _patrolRoutedBanner.Visible;
    public bool IsSquadWipedBannerVisible => _squadWipedBanner != null && _squadWipedBanner.Visible;
    public string BergenStatusText => _bergenStatusLabel != null ? _bergenStatusLabel.Text : "";
    public string FirstAidText => _firstAidLabel != null ? _firstAidLabel.Text : "";

    public override void _Ready()
    {
        _pauseBanner = GetNodeOrNull<Control>(PauseBannerPath);
        _patrolRoutedBanner = GetNodeOrNull<Control>(PatrolRoutedBannerPath);
        _squadWipedBanner = GetNodeOrNull<Control>(SquadWipedBannerPath);
        _bergenStatusLabel = GetNodeOrNull<Label>(BergenStatusLabelPath);
        _firstAidLabel = GetNodeOrNull<Label>(FirstAidLabelPath);
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged += OnPauseChanged;
            _simulationHost.PatrolRouted += OnPatrolRouted;
            _simulationHost.SquadDefeated += OnSquadDefeated;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            UpdatePauseBanner(_simulationHost.IsPaused);
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
        else
        {
            UpdatePauseBanner(false);
            UpdateBanner(_patrolRoutedBanner, false);
            UpdateBanner(_squadWipedBanner, false);
            UpdateBergenStatus(false);
            UpdateFirstAidStatus(StayBehind.Core.Combat.DefaultFirstAidKits);
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged -= OnPauseChanged;
            _simulationHost.PatrolRouted -= OnPatrolRouted;
            _simulationHost.SquadDefeated -= OnSquadDefeated;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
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

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    private void ApplySnapshot(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        UpdateBanner(_patrolRoutedBanner, snapshot.IsPatrolRouted);
        UpdateBanner(_squadWipedBanner, snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Defeat);
        UpdateBergenStatus(snapshot.HasBergenCache);
        UpdateFirstAidStatus(snapshot.FirstAidKits);
    }

    private void UpdateBergenStatus(bool hasBergenCache)
    {
        if (_bergenStatusLabel != null)
        {
            _bergenStatusLabel.Text = hasBergenCache ? "BERGEN: CACHED" : "BERGEN: CARRIED";
        }
    }

    private void UpdateFirstAidStatus(int kits)
    {
        if (_firstAidLabel != null)
        {
            _firstAidLabel.Text = $"FIRST AID: {kits}";
        }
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
