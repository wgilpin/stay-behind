using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.PlayerInput;

namespace StayBehind.Presentation;

/// <summary>
/// Tactical HUD overlay displaying squad status, selected-soldier readiness card, prominent top-centre QRF countdown,
/// and mission banners while keeping pointer input transparent.
/// </summary>
public partial class TacticalHud : CanvasLayer
{
    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath CommandControllerPath { get; set; } = new("../CommandController");

    [Export]
    public NodePath QrfCountdownBannerPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner");

    [Export]
    public NodePath QrfCountdownHeaderLabelPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownHeaderLabel");

    [Export]
    public NodePath QrfCountdownTimerLabelPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownTimerLabel");

    [Export]
    public NodePath QrfCountdownBarPath { get; set; } = new("TopCenter/BannerStack/QrfCountdownBanner/MarginContainer/BannerContent/QrfCountdownBar");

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
    public NodePath ReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent/ReturnToHideoutButton");

    [Export]
    public NodePath SquadRetreatedBannerPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner");

    [Export]
    public NodePath SquadRetreatedLabelPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/SquadRetreatedLabel");

    [Export]
    public NodePath RetreatSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/RetreatSummaryLabel");

    [Export]
    public NodePath RetreatReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadRetreatedBanner/MarginContainer/BannerContent/RetreatReturnToHideoutButton");

    [Export]
    public NodePath SquadScatteredBannerPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner");

    [Export]
    public NodePath SquadScatteredLabelPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/SquadScatteredLabel");

    [Export]
    public NodePath ScatterSummaryLabelPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/ScatterSummaryLabel");

    [Export]
    public NodePath ScatterReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadScatteredBanner/MarginContainer/BannerContent/ScatterReturnToHideoutButton");

    [Export]
    public NodePath DefeatReturnToHideoutButtonPath { get; set; } = new("TopCenter/BannerStack/SquadWipedBanner/MarginContainer/BannerContent/DefeatReturnToHideoutButton");

    [Export]
    public NodePath BergenStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/BergenStatusLabel");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/FirstAidLabel");

    [Export]
    public NodePath StashLootLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/StashLootLabel");

    [Export]
    public NodePath DroneStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneStatusLabel");

    [Export]
    public NodePath DroneTelemetryLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/DroneTelemetryLabel");

    [Export]
    public NodePath WeatherStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/WeatherStatusLabel");

    [Export]
    public NodePath PatrolStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/PatrolStatusLabel");

    [Export]
    public NodePath QrfStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/QrfStatusLabel");

    [Export]
    public NodePath RelayObjectiveLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RelayObjectiveLabel");

    [Export]
    public NodePath RoeStatusLabelPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeStatusLabel");

    [Export]
    public NodePath RoeHoldButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeHoldButton");

    [Export]
    public NodePath RoeTightButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeTightButton");

    [Export]
    public NodePath RoeFreeButtonPath { get; set; } = new("TopLeft/SquadStatusPanel/MarginContainer/StatusStack/RoeButtonBar/RoeFreeButton");

    [Export]
    public NodePath RosterStackPath { get; set; } = new("TopRight/SquadRosterPanel/MarginContainer/RosterStack");

    [Export]
    public NodePath ControlLegendLabelPath { get; set; } = new("BottomRight/ControlLegendPanel/MarginContainer/ControlLegendLabel");

    [Export]
    public NodePath SelectedSoldierCardPath { get; set; } = new("BottomLeft/SelectedSoldierCard");

    [Export]
    public NodePath SelectedNameLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedNameLabel");

    [Export]
    public NodePath SelectedStanceLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedStanceLabel");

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
    public NodePath SelectedAmmoLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedAmmoLabel");

    [Export]
    public NodePath SelectedFirstAidLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedFirstAidLabel");

    [Export]
    public NodePath SelectedPocketLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedPocketLabel");

    [Export]
    public NodePath SelectedBergenLootLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedBergenLootLabel");

    [Export]
    public NodePath SelectedSearchLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedSearchLabel");

    [Export]
    public NodePath SelectedSearchBarPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedSearchBar");

    private SimulationHost _simulationHost;
    private CommandController _commandController;
    private Control _qrfCountdownBanner;
    private Label _qrfCountdownHeaderLabel;
    private Label _qrfCountdownTimerLabel;
    private ProgressBar _qrfCountdownBar;
    private StyleBoxFlat _qrfCountdownPanelStyle;
    private StyleBoxFlat _qrfCountdownFillStyle;
    private float _qrfTotalDurationSeconds;
    private float _qrfLastRemainingSeconds;
    private float _qrfTriggerFlashRemainingSeconds;
    private float _qrfPulsePhaseSeconds;
    private bool _isQrfWaveActive;
    private Control _pauseBanner;
    private Control _patrolRoutedBanner;
    private Control _squadWipedBanner;
    private Control _missionCompleteBanner;
    private Label _missionCompleteLabel;
    private Label _extractionSummaryLabel;
    private Button _returnToHideoutButton;
    private Control _squadRetreatedBanner;
    private Label _squadRetreatedLabel;
    private Label _retreatSummaryLabel;
    private Button _retreatReturnToHideoutButton;
    private Control _squadScatteredBanner;
    private Label _squadScatteredLabel;
    private Label _scatterSummaryLabel;
    private Button _scatterReturnToHideoutButton;
    private Button _defeatReturnToHideoutButton;
    private Label _bergenStatusLabel;
    private Label _firstAidLabel;
    private Label _stashLootLabel;
    private Label _droneStatusLabel;
    private Label _droneTelemetryLabel;
    private Label _weatherStatusLabel;
    private Label _patrolStatusLabel;
    private Label _qrfStatusLabel;
    private Label _relayObjectiveLabel;
    private Label _roeStatusLabel;
    private Button _roeHoldButton;
    private Button _roeTightButton;
    private Button _roeFreeButton;
    private StyleBoxFlat _roeActiveStyle;
    private StyleBoxFlat _roeInactiveStyle;
    private SquadRoe _activeHighlightedRoe = SquadRoe.WeaponsTight;
    private readonly Label[] _squadRosterRows = new Label[4];
    private Label _controlLegendLabel;
    private Control _selectedSoldierCard;
    private Label _selectedNameLabel;
    private Label _selectedStanceLabel;
    private Label _selectedHpLabel;
    private Label _selectedStaminaLabel;
    private ProgressBar _selectedStaminaBar;
    private Label _selectedAccuracyLabel;
    private Label _selectedBergenLabel;
    private Label _selectedAmmoLabel;
    private Label _selectedFirstAidLabel;
    private Label _selectedPocketLabel;
    private Label _selectedBergenLootLabel;
    private Label _selectedSearchLabel;
    private ProgressBar _selectedSearchBar;
    private string _selectedSoldierId;
    private bool _isGrenadeTargetingMode;

    public bool IsQrfCountdownBannerVisible => _qrfCountdownBanner != null && _qrfCountdownBanner.Visible;
    public string QrfCountdownHeaderText => _qrfCountdownHeaderLabel != null ? _qrfCountdownHeaderLabel.Text : "";
    public string QrfCountdownTimerText => _qrfCountdownTimerLabel != null ? _qrfCountdownTimerLabel.Text : "";
    public double QrfCountdownProgressValue => _qrfCountdownBar != null ? _qrfCountdownBar.Value : 0.0;
    public bool IsPauseBannerVisible => _pauseBanner != null && _pauseBanner.Visible;
    public bool IsPatrolRoutedBannerVisible => _patrolRoutedBanner != null && _patrolRoutedBanner.Visible;
    public bool IsSquadWipedBannerVisible => _squadWipedBanner != null && _squadWipedBanner.Visible;
    public bool IsMissionCompleteBannerVisible => _missionCompleteBanner != null && _missionCompleteBanner.Visible;
    public bool IsSquadRetreatedBannerVisible => _squadRetreatedBanner != null && _squadRetreatedBanner.Visible;
    public bool IsSquadScatteredBannerVisible => _squadScatteredBanner != null && _squadScatteredBanner.Visible;
    public bool IsReturnToHideoutVisible =>
        (_returnToHideoutButton != null && _returnToHideoutButton.Visible) ||
        (_retreatReturnToHideoutButton != null && _retreatReturnToHideoutButton.Visible) ||
        (_scatterReturnToHideoutButton != null && _scatterReturnToHideoutButton.Visible) ||
        (_defeatReturnToHideoutButton != null && _defeatReturnToHideoutButton.Visible);
    public string MissionCompleteText => _missionCompleteLabel != null ? _missionCompleteLabel.Text : "";
    public string ExtractionSummaryText => _extractionSummaryLabel != null ? _extractionSummaryLabel.Text : "";
    public string SquadRetreatedText => _squadRetreatedLabel != null ? _squadRetreatedLabel.Text : "";
    public string RetreatSummaryText => _retreatSummaryLabel != null ? _retreatSummaryLabel.Text : "";
    public string SquadScatteredText => _squadScatteredLabel != null ? _squadScatteredLabel.Text : "";
    public string ScatterSummaryText => _scatterSummaryLabel != null ? _scatterSummaryLabel.Text : "";
    public bool IsSelectedCardVisible => _selectedSoldierCard != null && _selectedSoldierCard.Visible;
    public string BergenStatusText => _bergenStatusLabel != null ? _bergenStatusLabel.Text : "";
    public string FirstAidText => _firstAidLabel != null ? _firstAidLabel.Text : "";
    public string DroneStatusText => _droneStatusLabel != null ? _droneStatusLabel.Text : "";
    public string DroneTelemetryText => _droneTelemetryLabel != null ? _droneTelemetryLabel.Text : "";
    public string WeatherStatusText => _weatherStatusLabel != null ? _weatherStatusLabel.Text : "";
    public string PatrolStatusText => _patrolStatusLabel != null ? _patrolStatusLabel.Text : "";
    public string QrfStatusText => _qrfStatusLabel != null ? _qrfStatusLabel.Text : "";
    public string RelayObjectiveText => _relayObjectiveLabel != null ? _relayObjectiveLabel.Text : "";
    public string RoeStatusText => _roeStatusLabel != null ? _roeStatusLabel.Text : "";
    public SquadRoe ActiveHighlightedRoe => _activeHighlightedRoe;
    public string ControlLegendText => _controlLegendLabel != null ? _controlLegendLabel.Text : "";
    public string SquadRosterText
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _squadRosterRows.Length; i++)
            {
                if (_squadRosterRows[i] != null && _squadRosterRows[i].Visible)
                {
                    if (sb.Length > 0)
                    {
                        sb.Append('\n');
                    }
                    sb.Append(_squadRosterRows[i].Text);
                }
            }

            return sb.ToString();
        }
    }

    public string GetSquadRosterRowText(int index)
    {
        if (index < 0 || index >= _squadRosterRows.Length || _squadRosterRows[index] == null)
        {
            return "";
        }

        return _squadRosterRows[index].Text;
    }

    public string SelectedSoldierNameText => _selectedNameLabel != null ? _selectedNameLabel.Text : "";
    public string SelectedStanceText => _selectedStanceLabel != null ? _selectedStanceLabel.Text : "";
    public string SelectedHpText => _selectedHpLabel != null ? _selectedHpLabel.Text : "";
    public string SelectedStaminaText => _selectedStaminaLabel != null ? _selectedStaminaLabel.Text : "";
    public string SelectedAccuracyText => _selectedAccuracyLabel != null ? _selectedAccuracyLabel.Text : "";
    public string SelectedBergenText => _selectedBergenLabel != null ? _selectedBergenLabel.Text : "";
    public string SelectedAmmoText => _selectedAmmoLabel != null ? _selectedAmmoLabel.Text : "";
    public string SelectedFirstAidText => _selectedFirstAidLabel != null ? _selectedFirstAidLabel.Text : "";
    public string StashLootText => _stashLootLabel != null ? _stashLootLabel.Text : "";
    public string SelectedPocketText => _selectedPocketLabel != null ? _selectedPocketLabel.Text : "";
    public string SelectedBergenLootText => _selectedBergenLootLabel != null ? _selectedBergenLootLabel.Text : "";
    public string SelectedSearchText => _selectedSearchLabel != null ? _selectedSearchLabel.Text : "";
    public bool IsSelectedSearchVisible => _selectedSearchBar != null && _selectedSearchBar.Visible;
    public double SelectedSearchProgressValue => _selectedSearchBar != null ? _selectedSearchBar.Value : 0.0;
    public double SelectedStaminaValue => _selectedStaminaBar != null ? _selectedStaminaBar.Value : 0.0;
    public double SelectedStaminaMax => _selectedStaminaBar != null ? _selectedStaminaBar.MaxValue : 0.0;

    public override void _Ready()
    {
        BindBannerAndReturnNodes();
        _bergenStatusLabel = GetNodeOrNull<Label>(BergenStatusLabelPath);
        _firstAidLabel = GetNodeOrNull<Label>(FirstAidLabelPath);
        _stashLootLabel = GetNodeOrNull<Label>(StashLootLabelPath);
        _droneStatusLabel = GetNodeOrNull<Label>(DroneStatusLabelPath);
        _droneTelemetryLabel = GetNodeOrNull<Label>(DroneTelemetryLabelPath);
        _weatherStatusLabel = GetNodeOrNull<Label>(WeatherStatusLabelPath);
        _patrolStatusLabel = GetNodeOrNull<Label>(PatrolStatusLabelPath);
        _qrfStatusLabel = GetNodeOrNull<Label>(QrfStatusLabelPath);
        _relayObjectiveLabel = GetNodeOrNull<Label>(RelayObjectiveLabelPath);
        _roeStatusLabel = GetNodeOrNull<Label>(RoeStatusLabelPath);
        _roeHoldButton = GetNodeOrNull<Button>(RoeHoldButtonPath);
        _roeTightButton = GetNodeOrNull<Button>(RoeTightButtonPath);
        _roeFreeButton = GetNodeOrNull<Button>(RoeFreeButtonPath);

        EnsureRoeButtonStyles();
        if (_roeHoldButton != null) _roeHoldButton.Pressed += OnRoeHoldPressed;
        if (_roeTightButton != null) _roeTightButton.Pressed += OnRoeTightPressed;
        if (_roeFreeButton != null) _roeFreeButton.Pressed += OnRoeFreePressed;
        BindSelectedCardAndRosterNodes();

        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _commandController = GetNodeOrNull<CommandController>(CommandControllerPath);

        if (_commandController != null)
        {
            _commandController.SelectionChanged += OnSelectionChanged;
            _commandController.GrenadeTargetingModeChanged += OnGrenadeTargetingModeChanged;
            _selectedSoldierId = _commandController.SelectedSoldierId;
            _isGrenadeTargetingMode = _commandController.IsGrenadeTargetingMode;
        }

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged += OnPauseChanged;
            _simulationHost.PatrolRouted += OnPatrolRouted;
            _simulationHost.SquadDefeated += OnSquadDefeated;
            _simulationHost.SquadExtracted += OnSquadExtracted;
            _simulationHost.SquadRetreatedMapEdge += OnSquadRetreatedMapEdge;
            _simulationHost.QrfTriggered += OnQrfTriggered;
            _simulationHost.QrfWaveSpawned += OnQrfWaveSpawned;
            _simulationHost.SquadScatteredByQrf += OnSquadScatteredByQrf;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            UpdatePauseBanner(_simulationHost.IsPaused);
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
        else
        {
            InitializeDefaultHudState();
        }
    }

    public override void _ExitTree()
    {
        if (_roeHoldButton != null) _roeHoldButton.Pressed -= OnRoeHoldPressed;
        if (_roeTightButton != null) _roeTightButton.Pressed -= OnRoeTightPressed;
        if (_roeFreeButton != null) _roeFreeButton.Pressed -= OnRoeFreePressed;
        UnbindKitBarNodes();
        if (_returnToHideoutButton != null) _returnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_retreatReturnToHideoutButton != null) _retreatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_scatterReturnToHideoutButton != null) _scatterReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_defeatReturnToHideoutButton != null) _defeatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;

        if (_commandController != null)
        {
            _commandController.SelectionChanged -= OnSelectionChanged;
            _commandController.GrenadeTargetingModeChanged -= OnGrenadeTargetingModeChanged;
        }

        if (_simulationHost != null)
        {
            _simulationHost.PauseChanged -= OnPauseChanged;
            _simulationHost.PatrolRouted -= OnPatrolRouted;
            _simulationHost.SquadDefeated -= OnSquadDefeated;
            _simulationHost.SquadExtracted -= OnSquadExtracted;
            _simulationHost.SquadRetreatedMapEdge -= OnSquadRetreatedMapEdge;
            _simulationHost.QrfTriggered -= OnQrfTriggered;
            _simulationHost.QrfWaveSpawned -= OnQrfWaveSpawned;
            _simulationHost.SquadScatteredByQrf -= OnSquadScatteredByQrf;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
        }
    }

    private void OnPauseChanged(bool isPaused) => UpdatePauseBanner(isPaused);

    private void OnPatrolRouted() => UpdateBanner(_patrolRoutedBanner, true);

    private void OnSquadDefeated()
    {
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_squadWipedBanner, true);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), MissionOutcomeKind.Defeat);
    }

    private void OnSquadExtracted(int extractedCount, int lostCount)
    {
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_patrolRoutedBanner, false);
        var snapshot = _simulationHost?.CurrentSnapshot;
        if (snapshot != null && snapshot.Outcome == MissionOutcomeKind.Victory)
        {
            UpdateMissionCompleteBanner(snapshot);
        }
        else
        {
            UpdateMissionCompleteBanner(true, extractedCount, lostCount);
        }

        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), MissionOutcomeKind.Victory);
    }

    private void OnSquadRetreatedMapEdge(int retreatedCount, int lostCount)
    {
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateSquadRetreatedBanner(true, retreatedCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), MissionOutcomeKind.Retreated);
    }

    private void OnQrfTriggered(float durationSeconds)
    {
        _isQrfWaveActive = false;
        _qrfTotalDurationSeconds = Mathf.Max(1.0f, durationSeconds);
        _qrfTriggerFlashRemainingSeconds = 3.0f;
        _qrfPulsePhaseSeconds = 0.0f;
        if (_simulationHost != null)
        {
            UpdateQrfStatus(_simulationHost.CurrentSnapshot);
        }
    }

    private void OnQrfWaveSpawned(int waveIndex, int spawnedCount, Vector3 entryPosition)
    {
        _isQrfWaveActive = true;
        _qrfTriggerFlashRemainingSeconds = 3.0f;
        _qrfPulsePhaseSeconds = 0.0f;
        if (_simulationHost != null)
        {
            var snapshot = _simulationHost.CurrentSnapshot;
            if (snapshot != null && snapshot.QrfRemainingSeconds > 0.0f)
            {
                _qrfTotalDurationSeconds = Mathf.Max(1.0f, snapshot.QrfRemainingSeconds);
            }

            UpdateQrfStatus(snapshot);
        }
    }

    private void OnSquadScatteredByQrf(int scatteredCount, int lostCount)
    {
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateSquadScatteredBanner(true, scatteredCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), MissionOutcomeKind.Scattered);
    }

    public bool ReturnToHideout()
    {
        if (_simulationHost == null || !_simulationHost.IsCampaignRaid)
        {
            return false;
        }

        if (!_simulationHost.CompleteCampaignRaid())
        {
            return false;
        }

        var session = ResolveOperationSession();
        return session != null && session.ReturnToHideout();
    }

    private void OnReturnToHideoutPressed() => ReturnToHideout();

    private void ApplySnapshot(SimulationSnapshotDto snapshot)
    {
        bool inProgress = snapshot.Outcome == MissionOutcomeKind.InProgress;
        bool isRetreated = snapshot.Outcome == MissionOutcomeKind.Retreated;
        bool isScattered = snapshot.Outcome == MissionOutcomeKind.Scattered;
        UpdateBanner(_patrolRoutedBanner, snapshot.IsPatrolRouted && inProgress);
        UpdateBanner(_squadWipedBanner, snapshot.Outcome == MissionOutcomeKind.Defeat);
        UpdateMissionCompleteBanner(snapshot);
        UpdateSquadRetreatedBanner(
            isRetreated,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateSquadScatteredBanner(
            isScattered,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), snapshot.Outcome);
        if (snapshot.HasBaseEntrance)
        {
            UpdateWoodlandExtractionStatus(snapshot);
        }
        else
        {
            UpdateBergenStatus(snapshot.HasBergenCache, snapshot.CanExtract, snapshot.Outcome);
        }
        UpdateFirstAidStatus(snapshot.FirstAidKits);
        UpdateStashLootStatus(snapshot);
        UpdateDroneStatus(snapshot);
        UpdateWeatherStatus(snapshot.Weather, snapshot.EffectiveSightRange);
        UpdatePatrolStatus(snapshot);
        UpdateQrfStatus(snapshot);
        UpdateRelayObjectiveStatus(snapshot);
        UpdateRoeStatus(snapshot.Roe);
        UpdateSquadRoster(snapshot);
        UpdateSelectedSoldierCard(snapshot);
    }

    public static string FormatRoeStatusText(SquadRoe roe)
    {
        return roe switch
        {
            SquadRoe.WeaponsHold => "ROE: HOLD",
            SquadRoe.WeaponsFree => "ROE: FREE",
            _ => "ROE: TIGHT",
        };
    }

    public static string FormatPatrolGoalTag(PatrolGoalKind goal)
    {
        return goal switch
        {
            PatrolGoalKind.Bivouac => "BIVOUAC",
            PatrolGoalKind.VillageSweep => "SWEEP",
            _ => "PATROL"
        };
    }

    public static string FormatSoldierStanceTag(SoldierStance stance)
    {
        return stance switch
        {
            SoldierStance.Prone => " [PRONE]",
            SoldierStance.Kneeling => " [KNEEL]",
            _ => ""
        };
    }

    public static string FormatSoldierStanceLabel(SoldierStance stance)
    {
        return stance switch
        {
            SoldierStance.Prone => "STANCE: PRONE",
            SoldierStance.Kneeling => "STANCE: KNEEL",
            _ => "STANCE: STAND",
        };
    }

    public static string FormatBergenStatusText(bool hasBergenCache, bool canExtract)
    {
        if (!hasBergenCache)
        {
            return "BERGEN: CARRIED";
        }

        return canExtract ? "BERGEN: CACHED [EXTRACT READY]" : "BERGEN: CACHED";
    }

    public static string FormatSearchProgressText(SoldierSnapshotDto soldier)
    {
        if (soldier.IsBreaching)
        {
            return $"BREACHING {soldier.ActiveInteractionNodeId}: {soldier.InteractionRemainingSeconds:F1}s";
        }

        if (soldier.IsRigging)
        {
            return $"RIGGING {soldier.ActiveInteractionNodeId}: {soldier.InteractionRemainingSeconds:F1}s";
        }

        if (!soldier.IsSearching)
        {
            return "";
        }

        return $"SEARCHING {soldier.ActiveInteractionNodeId}: {soldier.InteractionRemainingSeconds:F1}s";
    }
}
