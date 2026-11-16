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
        _qrfCountdownBanner = GetNodeOrNull<Control>(QrfCountdownBannerPath);
        _qrfCountdownHeaderLabel = GetNodeOrNull<Label>(QrfCountdownHeaderLabelPath);
        _qrfCountdownTimerLabel = GetNodeOrNull<Label>(QrfCountdownTimerLabelPath);
        _qrfCountdownBar = GetNodeOrNull<ProgressBar>(QrfCountdownBarPath);
        _pauseBanner = GetNodeOrNull<Control>(PauseBannerPath);
        _patrolRoutedBanner = GetNodeOrNull<Control>(PatrolRoutedBannerPath);
        _squadWipedBanner = GetNodeOrNull<Control>(SquadWipedBannerPath);
        _missionCompleteBanner = GetNodeOrNull<Control>(MissionCompleteBannerPath);
        _missionCompleteLabel = GetNodeOrNull<Label>(MissionCompleteLabelPath);
        _extractionSummaryLabel = GetNodeOrNull<Label>(ExtractionSummaryLabelPath);
        _returnToHideoutButton = GetNodeOrNull<Button>(ReturnToHideoutButtonPath);
        _squadRetreatedBanner = GetNodeOrNull<Control>(SquadRetreatedBannerPath);
        _squadRetreatedLabel = GetNodeOrNull<Label>(SquadRetreatedLabelPath);
        _retreatSummaryLabel = GetNodeOrNull<Label>(RetreatSummaryLabelPath);
        _retreatReturnToHideoutButton = GetNodeOrNull<Button>(RetreatReturnToHideoutButtonPath);
        _squadScatteredBanner = GetNodeOrNull<Control>(SquadScatteredBannerPath);
        _squadScatteredLabel = GetNodeOrNull<Label>(SquadScatteredLabelPath);
        _scatterSummaryLabel = GetNodeOrNull<Label>(ScatterSummaryLabelPath);
        _scatterReturnToHideoutButton = GetNodeOrNull<Button>(ScatterReturnToHideoutButtonPath);
        _defeatReturnToHideoutButton = GetNodeOrNull<Button>(DefeatReturnToHideoutButtonPath);
        if (_returnToHideoutButton != null) _returnToHideoutButton.Pressed += OnReturnToHideoutPressed;
        if (_retreatReturnToHideoutButton != null) _retreatReturnToHideoutButton.Pressed += OnReturnToHideoutPressed;
        if (_scatterReturnToHideoutButton != null) _scatterReturnToHideoutButton.Pressed += OnReturnToHideoutPressed;
        if (_defeatReturnToHideoutButton != null) _defeatReturnToHideoutButton.Pressed += OnReturnToHideoutPressed;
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
        var rosterStack = GetNodeOrNull<Node>(RosterStackPath);
        for (int i = 0; i < _squadRosterRows.Length; i++)
        {
            _squadRosterRows[i] = rosterStack?.GetNodeOrNull<Label>($"SquadRow{i}");
        }

        _controlLegendLabel = GetNodeOrNull<Label>(ControlLegendLabelPath);
        _selectedSoldierCard = GetNodeOrNull<Control>(SelectedSoldierCardPath);
        _selectedNameLabel = GetNodeOrNull<Label>(SelectedNameLabelPath);
        _selectedStanceLabel = GetNodeOrNull<Label>(SelectedStanceLabelPath);
        _selectedHpLabel = GetNodeOrNull<Label>(SelectedHpLabelPath);
        _selectedStaminaLabel = GetNodeOrNull<Label>(SelectedStaminaLabelPath);
        _selectedStaminaBar = GetNodeOrNull<ProgressBar>(SelectedStaminaBarPath);
        _selectedAccuracyLabel = GetNodeOrNull<Label>(SelectedAccuracyLabelPath);
        _selectedBergenLabel = GetNodeOrNull<Label>(SelectedBergenLabelPath);
        _selectedAmmoLabel = GetNodeOrNull<Label>(SelectedAmmoLabelPath);
        _selectedFirstAidLabel = GetNodeOrNull<Label>(SelectedFirstAidLabelPath);
        _selectedPocketLabel = GetNodeOrNull<Label>(SelectedPocketLabelPath);
        _selectedBergenLootLabel = GetNodeOrNull<Label>(SelectedBergenLootLabelPath);
        _selectedSearchLabel = GetNodeOrNull<Label>(SelectedSearchLabelPath);
        _selectedSearchBar = GetNodeOrNull<ProgressBar>(SelectedSearchBarPath);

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
            _simulationHost.SquadRetreatedMapEdge += OnSquadRetreatedMapEdge;
            _simulationHost.QrfTriggered += OnQrfTriggered;
            _simulationHost.SquadScatteredByQrf += OnSquadScatteredByQrf;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            UpdatePauseBanner(_simulationHost.IsPaused);
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
        else
        {
            UpdatePauseBanner(false);
            UpdateBanner(_qrfCountdownBanner, false);
            UpdateBanner(_patrolRoutedBanner, false);
            UpdateBanner(_squadWipedBanner, false);
            UpdateBanner(_missionCompleteBanner, false);
            UpdateBanner(_squadRetreatedBanner, false);
            UpdateBanner(_squadScatteredBanner, false);
            UpdateReturnToHideoutButtons(false, MissionOutcomeKind.InProgress);
            UpdateBergenStatus(false, false);
            UpdateFirstAidStatus(Combat.DefaultFirstAidKits);
            UpdateDroneStatus(null);
            UpdateWeatherStatus(WeatherCondition.Clear, Simulation.DefaultMaxSightRange);
            UpdatePatrolStatus(null);
            UpdateQrfStatus(null);
            UpdateRelayObjectiveStatus(null);
            UpdateRoeStatus(SquadRoe.WeaponsTight);
            UpdateSquadRoster(null);
            UpdateSelectedSoldierCard(null);
        }
    }

    public override void _ExitTree()
    {
        if (_roeHoldButton != null) _roeHoldButton.Pressed -= OnRoeHoldPressed;
        if (_roeTightButton != null) _roeTightButton.Pressed -= OnRoeTightPressed;
        if (_roeFreeButton != null) _roeFreeButton.Pressed -= OnRoeFreePressed;
        if (_returnToHideoutButton != null) _returnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_retreatReturnToHideoutButton != null) _retreatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_scatterReturnToHideoutButton != null) _scatterReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_defeatReturnToHideoutButton != null) _defeatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;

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
            _simulationHost.SquadRetreatedMapEdge -= OnSquadRetreatedMapEdge;
            _simulationHost.QrfTriggered -= OnQrfTriggered;
            _simulationHost.SquadScatteredByQrf -= OnSquadScatteredByQrf;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
        }
    }

    public override void _Process(double delta)
    {
        if (_qrfCountdownBanner == null || !_qrfCountdownBanner.Visible)
        {
            return;
        }

        float dt = (float)delta;
        if (_qrfTriggerFlashRemainingSeconds > 0.0f)
        {
            _qrfTriggerFlashRemainingSeconds = Mathf.Max(0.0f, _qrfTriggerFlashRemainingSeconds - dt);
        }

        bool shouldPulse = _qrfTriggerFlashRemainingSeconds > 0.0f || IsQrfCountdownCritical(_qrfLastRemainingSeconds);
        float pulseFactor = 0.0f;
        if (shouldPulse)
        {
            float frequencyHz = _qrfLastRemainingSeconds <= QrfFinalUrgencyThresholdSeconds ? 3.2f : 1.8f;
            _qrfPulsePhaseSeconds += dt * frequencyHz * Mathf.Tau;
            pulseFactor = 0.5f + (0.5f * Mathf.Sin(_qrfPulsePhaseSeconds));
        }
        else
        {
            _qrfPulsePhaseSeconds = 0.0f;
        }

        ApplyQrfCountdownBannerStyle(_qrfLastRemainingSeconds, pulseFactor);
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
        _qrfTotalDurationSeconds = Mathf.Max(1.0f, durationSeconds);
        _qrfTriggerFlashRemainingSeconds = 3.0f;
        _qrfPulsePhaseSeconds = 0.0f;
        if (_simulationHost != null)
        {
            UpdateQrfStatus(_simulationHost.CurrentSnapshot);
        }
    }

    private void OnSquadScatteredByQrf(int scatteredCount, int lostCount)
    {
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateSquadScatteredBanner(true, scatteredCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), MissionOutcomeKind.Scattered);
    }

    private OperationSession ResolveOperationSession()
    {
        if (IsInsideTree())
        {
            return GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance;
        }

        return OperationSession.Instance;
    }

    private bool IsCampaignReturnToHideoutAllowed()
    {
        if (_simulationHost == null || !_simulationHost.IsCampaignRaid)
        {
            return false;
        }

        var session = ResolveOperationSession();
        return session == null || session.IsOperationActive;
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

    private void UpdateReturnToHideoutButtons(bool isCampaignRaid, MissionOutcomeKind outcome)
    {
        bool show = ShouldShowReturnToHideoutButton(isCampaignRaid, outcome);
        if (_returnToHideoutButton != null)
        {
            _returnToHideoutButton.Visible = show && outcome == MissionOutcomeKind.Victory;
        }

        if (_retreatReturnToHideoutButton != null)
        {
            _retreatReturnToHideoutButton.Visible = show && outcome == MissionOutcomeKind.Retreated;
        }

        if (_scatterReturnToHideoutButton != null)
        {
            _scatterReturnToHideoutButton.Visible = show && outcome == MissionOutcomeKind.Scattered;
        }

        if (_defeatReturnToHideoutButton != null)
        {
            _defeatReturnToHideoutButton.Visible = show && outcome == MissionOutcomeKind.Defeat;
        }
    }

    private void OnSelectionChanged(string actorId)
    {
        _selectedSoldierId = string.IsNullOrEmpty(actorId) ? null : actorId;
        if (_simulationHost != null)
        {
            var snapshot = _simulationHost.CurrentSnapshot;
            UpdateSquadRoster(snapshot);
            UpdateSelectedSoldierCard(snapshot);
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            ApplySnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    private void ApplySnapshot(SimulationSnapshotDto snapshot)
    {
        bool inProgress = snapshot.Outcome == MissionOutcomeKind.InProgress;
        bool isVictory = snapshot.Outcome == MissionOutcomeKind.Victory;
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

    private void UpdateQrfStatus(SimulationSnapshotDto snapshot)
    {
        if (_qrfStatusLabel != null)
        {
            bool showLeft = snapshot != null && snapshot.IsQrfEnabled;
            _qrfStatusLabel.Visible = showLeft;
            if (showLeft)
            {
                _qrfStatusLabel.Text = FormatQrfStatusText(snapshot);
                Color color = !snapshot.HasQrfTimer
                    ? new Color(0.58f, 0.88f, 0.68f)
                    : snapshot.QrfRemainingSeconds <= 20.0f
                        ? new Color(0.98f, 0.38f, 0.34f)
                        : new Color(0.98f, 0.82f, 0.38f);
                _qrfStatusLabel.AddThemeColorOverride("font_color", color);
            }
        }

        bool showTopBanner = ShouldShowQrfCountdownBanner(snapshot);
        if (!showTopBanner)
        {
            if (snapshot == null || !snapshot.HasQrfTimer)
            {
                _qrfTotalDurationSeconds = 0.0f;
                _qrfLastRemainingSeconds = 0.0f;
                _qrfTriggerFlashRemainingSeconds = 0.0f;
                _qrfPulsePhaseSeconds = 0.0f;
            }

            UpdateBanner(_qrfCountdownBanner, false);
            return;
        }

        _qrfLastRemainingSeconds = Mathf.Max(0.0f, snapshot.QrfRemainingSeconds);
        if (_qrfTotalDurationSeconds <= 0.0f || _qrfLastRemainingSeconds > _qrfTotalDurationSeconds)
        {
            float sessionExpected = OperationSession.Instance != null ? OperationSession.Instance.ExpectedQrfSeconds : 0.0f;
            _qrfTotalDurationSeconds = Mathf.Max(1.0f, Mathf.Max(_qrfLastRemainingSeconds, sessionExpected));
        }

        UpdateBanner(_qrfCountdownBanner, true);
        if (_qrfCountdownHeaderLabel != null)
        {
            _qrfCountdownHeaderLabel.Text = FormatQrfCountdownHeaderText(snapshot);
        }

        if (_qrfCountdownTimerLabel != null)
        {
            _qrfCountdownTimerLabel.Text = FormatQrfCountdownClockText(snapshot);
        }

        if (_qrfCountdownBar != null)
        {
            _qrfCountdownBar.MaxValue = 100.0;
            _qrfCountdownBar.Value = ComputeQrfCountdownProgressPercent(_qrfLastRemainingSeconds, _qrfTotalDurationSeconds);
        }

        ApplyQrfCountdownBannerStyle(_qrfLastRemainingSeconds, 0.0f);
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

    private void OnRoeHoldPressed() => SelectRoe(SquadRoe.WeaponsHold);
    private void OnRoeTightPressed() => SelectRoe(SquadRoe.WeaponsTight);
    private void OnRoeFreePressed() => SelectRoe(SquadRoe.WeaponsFree);

    private void SelectRoe(SquadRoe roe)
    {
        if (_commandController != null)
        {
            _commandController.HandleSetSquadRoe(roe);
        }
        else
        {
            _simulationHost?.SetSquadRoe(roe);
        }
    }

    private void EnsureRoeButtonStyles()
    {
        if (_roeActiveStyle == null)
        {
            _roeActiveStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.22f, 0.34f, 0.24f, 0.96f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                BorderColor = new Color(0.95f, 0.84f, 0.36f, 0.98f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
            };
        }

        if (_roeInactiveStyle == null)
        {
            _roeInactiveStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.13f, 0.15f, 0.88f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = new Color(0.36f, 0.42f, 0.38f, 0.85f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
            };
        }
    }

    private void UpdateRoeStatus(SquadRoe roe)
    {
        _activeHighlightedRoe = roe;
        if (_roeStatusLabel != null)
        {
            _roeStatusLabel.Text = FormatRoeStatusText(roe);
            _roeStatusLabel.AddThemeColorOverride(
                "font_color",
                roe switch
                {
                    SquadRoe.WeaponsHold => new Color(0.58f, 0.86f, 0.96f),
                    SquadRoe.WeaponsFree => new Color(0.96f, 0.46f, 0.40f),
                    _ => new Color(0.96f, 0.88f, 0.48f),
                });
        }

        ApplyRoeButtonHighlight(_roeHoldButton, roe == SquadRoe.WeaponsHold);
        ApplyRoeButtonHighlight(_roeTightButton, roe == SquadRoe.WeaponsTight);
        ApplyRoeButtonHighlight(_roeFreeButton, roe == SquadRoe.WeaponsFree);
    }

    private void ApplyRoeButtonHighlight(Button button, bool isActive)
    {
        if (button == null)
        {
            return;
        }

        EnsureRoeButtonStyles();
        var style = isActive ? _roeActiveStyle : _roeInactiveStyle;
        button.AddThemeStyleboxOverride("normal", style);
        button.AddThemeStyleboxOverride("hover", style);
        button.AddThemeStyleboxOverride("pressed", style);
        button.AddThemeColorOverride(
            "font_color",
            isActive ? new Color(0.98f, 0.92f, 0.46f) : new Color(0.78f, 0.82f, 0.78f));
        button.SelfModulate = isActive ? new Color(1.0f, 1.0f, 1.0f, 1.0f) : new Color(0.75f, 0.78f, 0.75f, 0.9f);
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

    private void UpdateBergenStatus(
        bool hasBergenCache,
        bool canExtract,
        MissionOutcomeKind outcome = MissionOutcomeKind.InProgress)
    {
        if (_bergenStatusLabel != null)
        {
            _bergenStatusLabel.Text = FormatSquadBergenStatusText(hasBergenCache, canExtract, outcome);
        }
    }

    public static string FormatSearchProgressText(SoldierSnapshotDto soldier)
    {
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

    private void UpdateMissionCompleteBanner(bool visible, int extractedCount, int lostCount)
    {
        UpdateBanner(_missionCompleteBanner, visible);
        if (visible && _extractionSummaryLabel != null)
        {
            _extractionSummaryLabel.Text = $"EXTRACTED: {extractedCount} | LOST: {lostCount}";
        }
    }

    private void UpdateSquadRetreatedBanner(bool visible, int retreatedCount, int lostCount)
    {
        UpdateBanner(_squadRetreatedBanner, visible);
        if (visible && _retreatSummaryLabel != null)
        {
            _retreatSummaryLabel.Text = FormatRetreatSummaryText(retreatedCount, lostCount);
        }
    }

    private void UpdateSquadScatteredBanner(bool visible, int scatteredCount, int lostCount)
    {
        UpdateBanner(_squadScatteredBanner, visible);
        if (visible && _scatterSummaryLabel != null)
        {
            _scatterSummaryLabel.Text = FormatScatterSummaryText(scatteredCount, lostCount);
        }
    }

    private void UpdatePauseBanner(bool isPaused) => UpdateBanner(_pauseBanner, isPaused);

    private static void UpdateBanner(Control banner, bool visible)
    {
        if (banner != null)
        {
            banner.Visible = visible;
        }
    }
}
