using Godot;
using StayBehind.CoreBridge;
using StayBehind.PlayerInput;

namespace StayBehind.Presentation;

/// <summary>
/// Tactical HUD overlay displaying squad status, selected-soldier readiness card, and mission banners
/// while keeping pointer input transparent.
/// </summary>
public partial class TacticalHud : CanvasLayer
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath CommandControllerPath { get; set; } = new("../CommandController");

    [Export]
    public NodePath PauseBannerPath { get; set; } = new("TopCenter/BannerStack/PauseBanner");

    [Export]
    public NodePath PatrolRoutedBannerPath { get; set; } = new("TopCenter/BannerStack/PatrolRoutedBanner");

    [Export]
    public NodePath SquadWipedBannerPath { get; set; } = new("TopCenter/BannerStack/SquadWipedBanner");

    [Export]
    public NodePath MissionCompleteBannerPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner");

    [Export]
    public NodePath MissionCompleteLabelPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/MissionCompleteLabel");

    [Export]
    public NodePath ExtractionSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/ExtractionSummaryLabel");

    [Export]
    public NodePath BergenStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/BergenStatusLabel");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/FirstAidLabel");

    [Export]
    public NodePath DroneStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneStatusLabel");

    [Export]
    public NodePath DroneTelemetryLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneTelemetryLabel");

    [Export]
    public NodePath WeatherStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/WeatherStatusLabel");

    [Export]
    public NodePath SelectedSoldierCardPath { get; set; } = new("BottomLeft/SelectedSoldierCard");

    [Export]
    public NodePath SelectedNameLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedNameLabel");

    [Export]
    public NodePath SelectedHpLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedHpLabel");

    [Export]
    public NodePath SelectedStaminaLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStaminaLabel");

    [Export]
    public NodePath SelectedStaminaBarPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStaminaBar");

    [Export]
    public NodePath SelectedAccuracyLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedAccuracyLabel");

    [Export]
    public NodePath SelectedBergenLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedBergenLabel");

    [Export]
    public NodePath SelectedFirstAidLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedFirstAidLabel");

    private SimulationHost _simulationHost;
    private CommandController _commandController;
    private Control _pauseBanner;
    private Control _patrolRoutedBanner;
    private Control _squadWipedBanner;
    private Control _missionCompleteBanner;
    private Label _missionCompleteLabel;
    private Label _extractionSummaryLabel;
    private Label _bergenStatusLabel;
    private Label _firstAidLabel;
    private Label _droneStatusLabel;
    private Label _droneTelemetryLabel;
    private Label _weatherStatusLabel;
    private Control _selectedSoldierCard;
    private Label _selectedNameLabel;
    private Label _selectedHpLabel;
    private Label _selectedStaminaLabel;
    private ProgressBar _selectedStaminaBar;
    private Label _selectedAccuracyLabel;
    private Label _selectedBergenLabel;
    private Label _selectedFirstAidLabel;
    private string _selectedSoldierId;

    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;
    public bool IsPatrolRoutedBannerVisible => _patrolRoutedBanner != null && _patrolRoutedBanner.Visible;
    public bool IsSquadWipedBannerVisible => _squadWipedBanner != null && _squadWipedBanner.Visible;
    public bool IsMissionCompleteBannerVisible => _missionCompleteBanner != null && _missionCompleteBanner.Visible;
    public string MissionCompleteText => _missionCompleteLabel != null ? _missionCompleteLabel.Text : "";
    public string ExtractionSummaryText => _extractionSummaryLabel != null ? _extractionSummaryLabel.Text : "";
    public bool IsSelectedCardVisible => _selectedSoldierCard != null && _selectedSoldierCard.Visible;
    public string BergenStatusText => _bergenStatusLabel != null ? _bergenStatusLabel.Text : "";
    public string FirstAidText => _firstAidLabel != null ? _firstAidLabel.Text : "";
    public string DroneStatusText => _droneStatusLabel != null ? _droneStatusLabel.Text : "";
    public string DroneTelemetryText => _droneTelemetryLabel != null ? _droneTelemetryLabel.Text : "";
    public string WeatherStatusText => _weatherStatusLabel != null ? _weatherStatusLabel.Text : "";
    public string SelectedSoldierNameText => _selectedNameLabel != null ? _selectedNameLabel.Text : "";
    public string SelectedHpText => _selectedHpLabel != null ? _selectedHpLabel.Text : "";
    public string SelectedStaminaText => _selectedStaminaLabel != null ? _selectedStaminaLabel.Text : "";
    public string SelectedAccuracyText => _selectedAccuracyLabel != null ? _selectedAccuracyLabel.Text : "";
    public string SelectedBergenText => _selectedBergenLabel != null ? _selectedBergenLabel.Text : "";
    public string SelectedFirstAidText => _selectedFirstAidLabel != null ? _selectedFirstAidLabel.Text : "";
    public double SelectedStaminaValue => _selectedStaminaBar != null ? _selectedStaminaBar.Value : 0.0;
    public double SelectedStaminaMax => _selectedStaminaBar != null ? _selectedStaminaBar.MaxValue : 0.0;

    public override void _Ready()
    {
        _pauseBanner = GetNodeOrNull<Control>(PauseBannerPath);
        _patrolRoutedBanner = GetNodeOrNull<Control>(PatrolRoutedBannerPath);
        _squadWipedBanner = GetNodeOrNull<Control>(SquadWipedBannerPath);
        _missionCompleteBanner = GetNodeOrNull<Control>(MissionCompleteBannerPath);
        _missionCompleteLabel = GetNodeOrNull<Label>(MissionCompleteLabelPath);
        _extractionSummaryLabel = GetNodeOrNull<Label>(ExtractionSummaryLabelPath);
        _bergenStatusLabel = GetNodeOrNull<Label>(BergenStatusLabelPath);
        _firstAidLabel = GetNodeOrNull<Label>(FirstAidLabelPath);
        _droneStatusLabel = GetNodeOrNull<Label>(DroneStatusLabelPath);
        _droneTelemetryLabel = GetNodeOrNull<Label>(DroneTelemetryLabelPath);
        _weatherStatusLabel = GetNodeOrNull<Label>(WeatherStatusLabelPath);
        _selectedSoldierCard = GetNodeOrNull<Control>(SelectedSoldierCardPath);
        _selectedNameLabel = GetNodeOrNull<Label>(SelectedNameLabelPath);
        _selectedHpLabel = GetNodeOrNull<Label>(SelectedHpLabelPath);
        _selectedStaminaLabel = GetNodeOrNull<Label>(SelectedStaminaLabelPath);
        _selectedStaminaBar = GetNodeOrNull<ProgressBar>(SelectedStaminaBarPath);
        _selectedAccuracyLabel = GetNodeOrNull<Label>(SelectedAccuracyLabelPath);
        _selectedBergenLabel = GetNodeOrNull<Label>(SelectedBergenLabelPath);
        _selectedFirstAidLabel = GetNodeOrNull<Label>(SelectedFirstAidLabelPath);

        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _commandController = GetNodeOrNull<CommandController>(CommandControllerPath);

        if (_commandController != null)
        {
            _commandController.SelectionChanged += OnSelectionChanged;
            _selectedSoldierId = _commandController.SelectedSoldierId;
        }

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged += OnPauseChanged;
            _simulationHost.PatrolRouted += OnPatrolRouted;
            _simulationHost.SquadDefeated += OnSquadDefeated;
            _simulationHost.SquadExtracted += OnSquadExtracted;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            UpdatePauseBanner(_simulationHost.IsPaused);
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
        else
        {
            UpdatePauseBanner(false);
            UpdateBanner(_patrolRoutedBanner, false);
            UpdateBanner(_squadWipedBanner, false);
            UpdateBanner(_missionCompleteBanner, false);
            UpdateBergenStatus(false);
            UpdateFirstAidStatus(StayBehind.Core.Combat.DefaultFirstAidKits);
            UpdateDroneStatus(null);
            UpdateWeatherStatus(StayBehind.Core.WeatherCondition.Clear);
            UpdateSelectedSoldierCard(null);
        }
    }

    public override void _ExitTree()
    {
        if (_commandController != null)
        {
            _commandController.SelectionChanged -= OnSelectionChanged;
        }

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged -= OnPauseChanged;
            _simulationHost.PatrolRouted -= OnPatrolRouted;
            _simulationHost.SquadDefeated -= OnSquadDefeated;
            _simulationHost.SquadExtracted -= OnSquadExtracted;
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

    private void OnSquadExtracted(int extractedCount, int lostCount)
    {
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateMissionCompleteBanner(true, extractedCount, lostCount);
    }

    private void OnSelectionChanged(string actorId)
    {
        _selectedSoldierId = string.IsNullOrEmpty(actorId) ? null : actorId;
        if (_simulationHost != null)
        {
            UpdateSelectedSoldierCard(_simulationHost.CurrentSnapshot);
        }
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
        bool inProgress = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.InProgress;
        bool isVictory = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Victory;
        UpdateBanner(_patrolRoutedBanner, snapshot.IsPatrolRouted && inProgress);
        UpdateBanner(_squadWipedBanner, snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Defeat);
        UpdateMissionCompleteBanner(
            isVictory,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateBergenStatus(snapshot.HasBergenCache);
        UpdateFirstAidStatus(snapshot.FirstAidKits);
        UpdateDroneStatus(snapshot);
        UpdateWeatherStatus(snapshot.Weather);
        UpdateSelectedSoldierCard(snapshot);
    }

    private void UpdateWeatherStatus(StayBehind.Core.WeatherCondition weather)
    {
        if (_weatherStatusLabel == null)
        {
            return;
        }

        _weatherStatusLabel.Text = weather switch
        {
            StayBehind.Core.WeatherCondition.Rain => "WEATHER: RAIN",
            StayBehind.Core.WeatherCondition.Fog => "WEATHER: FOG",
            StayBehind.Core.WeatherCondition.Snow => "WEATHER: SNOW",
            _ => "WEATHER: CLEAR"
        };
    }

    private void UpdateMissionCompleteBanner(bool visible, int extractedCount, int lostCount)
    {
        UpdateBanner(_missionCompleteBanner, visible);
        if (visible && _extractionSummaryLabel != null)
        {
            _extractionSummaryLabel.Text = $"EXTRACTED: {extractedCount} | LOST: {lostCount}";
        }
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

    private void UpdateDroneStatus(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasDrone)
        {
            if (_droneStatusLabel != null)
            {
                _droneStatusLabel.Text = "DRONE: NONE";
            }

            if (_droneTelemetryLabel != null)
            {
                _droneTelemetryLabel.Text = "BAT: -- | SIG: --";
            }

            return;
        }

        var drone = snapshot.Drone;
        if (_droneStatusLabel != null)
        {
            _droneStatusLabel.Text = drone.FlightMode switch
            {
                StayBehind.Core.DroneFlightMode.Piloted => "DRONE: PILOTED",
                StayBehind.Core.DroneFlightMode.HoverLocked => "DRONE: HOVER-LOCKED",
                _ => "DRONE: GROUNDED"
            };
        }

        if (_droneTelemetryLabel != null)
        {
            int batteryPct = Mathf.RoundToInt(Mathf.Clamp(drone.Battery, 0.0f, 1.0f) * 100.0f);
            int signalPct = Mathf.RoundToInt(Mathf.Clamp(drone.SignalQuality, 0.0f, 1.0f) * 100.0f);
            _droneTelemetryLabel.Text = drone.Battery <= 0.0f
                ? "BAT: 0% | SIG: 0% (EMPTY)"
                : $"BAT: {batteryPct}% | SIG: {signalPct}%";
        }
    }

    private void UpdateSelectedSoldierCard(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (_selectedSoldierCard == null)
        {
            return;
        }

        if (snapshot == null || string.IsNullOrEmpty(_selectedSoldierId))
        {
            _selectedSoldierCard.Visible = false;
            return;
        }

        StayBehind.Core.SoldierSnapshotDto? found = null;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == _selectedSoldierId)
            {
                found = snapshot.Soldiers[i];
                break;
            }
        }

        if (!found.HasValue || found.Value.Hp <= 0)
        {
            _selectedSoldierCard.Visible = false;
            return;
        }

        var soldier = found.Value;
        _selectedSoldierCard.Visible = true;

        if (_selectedNameLabel != null)
        {
            _selectedNameLabel.Text = soldier.IsSprinting
                ? $"SOLDIER: {soldier.Id} [SPRINT]"
                : $"SOLDIER: {soldier.Id}";
        }

        if (_selectedHpLabel != null)
        {
            _selectedHpLabel.Text = $"HP: {soldier.Hp}/{soldier.RevivedCap}";
        }

        if (_selectedStaminaLabel != null)
        {
            _selectedStaminaLabel.Text = $"STAMINA: {soldier.Stamina:F0} / {soldier.MaxStamina:F0}";
        }

        if (_selectedStaminaBar != null)
        {
            _selectedStaminaBar.MaxValue = Mathf.Max(1.0f, soldier.MaxStamina);
            _selectedStaminaBar.Value = Mathf.Clamp(soldier.Stamina, 0.0f, soldier.MaxStamina);
        }

        if (_selectedAccuracyLabel != null)
        {
            int accuracyPct = Mathf.RoundToInt(soldier.AccuracyMultiplier * 100.0f);
            _selectedAccuracyLabel.Text = $"ACCURACY: {accuracyPct}%";
        }

        if (_selectedBergenLabel != null)
        {
            _selectedBergenLabel.Text = snapshot.HasBergenCache ? "BERGEN: CACHED" : "BERGEN: CARRIED";
        }

        if (_selectedFirstAidLabel != null)
        {
            _selectedFirstAidLabel.Text = $"FIRST AID: {snapshot.FirstAidKits}";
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
