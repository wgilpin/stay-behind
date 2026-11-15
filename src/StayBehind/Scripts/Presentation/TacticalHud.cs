using Godot;
using StayBehind.Core;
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
            _simulationHost.SquadScatteredByQrf += OnSquadScatteredByQrf;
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
            UpdateBanner(_squadRetreatedBanner, false);
            UpdateBanner(_squadScatteredBanner, false);
            UpdateReturnToHideoutButtons(false, StayBehind.Core.MissionOutcomeKind.InProgress);
            UpdateBergenStatus(false, false);
            UpdateFirstAidStatus(StayBehind.Core.Combat.DefaultFirstAidKits);
            UpdateDroneStatus(null);
            UpdateWeatherStatus(StayBehind.Core.WeatherCondition.Clear, StayBehind.Core.Simulation.DefaultMaxSightRange);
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
            _simulationHost.SquadScatteredByQrf -= OnSquadScatteredByQrf;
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
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), StayBehind.Core.MissionOutcomeKind.Defeat);
    }

    private void OnSquadExtracted(int extractedCount, int lostCount)
    {
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateMissionCompleteBanner(true, extractedCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), StayBehind.Core.MissionOutcomeKind.Victory);
    }

    private void OnSquadRetreatedMapEdge(int retreatedCount, int lostCount)
    {
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateSquadRetreatedBanner(true, retreatedCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), StayBehind.Core.MissionOutcomeKind.Retreated);
    }

    private void OnSquadScatteredByQrf(int scatteredCount, int lostCount)
    {
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateSquadScatteredBanner(true, scatteredCount, lostCount);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), StayBehind.Core.MissionOutcomeKind.Scattered);
    }

    private bool IsCampaignReturnToHideoutAllowed()
    {
        if (_simulationHost == null || !_simulationHost.IsCampaignRaid)
        {
            return false;
        }

        var session = OperationSession.Instance;
        return session == null || session.IsOperationActive;
    }

    public static bool ShouldShowReturnToHideoutButton(bool isCampaignRaid, StayBehind.Core.MissionOutcomeKind outcome)
    {
        return isCampaignRaid &&
               (outcome == StayBehind.Core.MissionOutcomeKind.Victory ||
                outcome == StayBehind.Core.MissionOutcomeKind.Retreated ||
                outcome == StayBehind.Core.MissionOutcomeKind.Scattered ||
                outcome == StayBehind.Core.MissionOutcomeKind.Defeat);
    }

    public static bool ShouldShowReturnToHideoutButtonForOperation(
        bool isCampaignRaid,
        bool isOperationActive,
        StayBehind.Core.MissionOutcomeKind outcome)
    {
        return isOperationActive && ShouldShowReturnToHideoutButton(isCampaignRaid, outcome);
    }

    public static string FormatRetreatSummaryText(int retreatedCount, int lostCount)
    {
        return $"RETREATED: {retreatedCount} | LOST: {lostCount}";
    }

    public static string FormatScatterSummaryText(int scatteredCount, int lostCount)
    {
        return $"SCATTERED: {scatteredCount} | LOST: {lostCount}";
    }

    public static string FormatQrfStatusText(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsQrfEnabled)
        {
            return "QRF: OFF";
        }

        if (!snapshot.HasQrfTimer)
        {
            return "QRF: COVERT";
        }

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0.0f, snapshot.QrfRemainingSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"QRF: {minutes:00}:{seconds:00}";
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

        if (IsInsideTree())
        {
            GetTree().ChangeSceneToFile(HideoutScreenController.HideoutScenePath);
        }

        return true;
    }

    private void OnReturnToHideoutPressed()
    {
        ReturnToHideout();
    }

    private void UpdateReturnToHideoutButtons(bool isCampaignRaid, StayBehind.Core.MissionOutcomeKind outcome)
    {
        bool show = ShouldShowReturnToHideoutButton(isCampaignRaid, outcome);
        if (_returnToHideoutButton != null)
        {
            _returnToHideoutButton.Visible = show && outcome == StayBehind.Core.MissionOutcomeKind.Victory;
        }

        if (_retreatReturnToHideoutButton != null)
        {
            _retreatReturnToHideoutButton.Visible = show && outcome == StayBehind.Core.MissionOutcomeKind.Retreated;
        }

        if (_scatterReturnToHideoutButton != null)
        {
            _scatterReturnToHideoutButton.Visible = show && outcome == StayBehind.Core.MissionOutcomeKind.Scattered;
        }

        if (_defeatReturnToHideoutButton != null)
        {
            _defeatReturnToHideoutButton.Visible = show && outcome == StayBehind.Core.MissionOutcomeKind.Defeat;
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

    private void ApplySnapshot(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        bool inProgress = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.InProgress;
        bool isVictory = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Victory;
        bool isRetreated = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Retreated;
        bool isScattered = snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Scattered;
        UpdateBanner(_patrolRoutedBanner, snapshot.IsPatrolRouted && inProgress);
        UpdateBanner(_squadWipedBanner, snapshot.Outcome == StayBehind.Core.MissionOutcomeKind.Defeat);
        UpdateMissionCompleteBanner(
            isVictory,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateSquadRetreatedBanner(
            isRetreated,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateSquadScatteredBanner(
            isScattered,
            snapshot.ExtractedSoldierIds.Length,
            snapshot.LostSoldierIds.Length);
        UpdateReturnToHideoutButtons(IsCampaignReturnToHideoutAllowed(), snapshot.Outcome);
        UpdateBergenStatus(snapshot.HasBergenCache, snapshot.CanExtract);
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

    private void UpdateWeatherStatus(StayBehind.Core.WeatherCondition weather, float effectiveSightRange)
    {
        if (_weatherStatusLabel == null)
        {
            return;
        }

        string label = weather switch
        {
            StayBehind.Core.WeatherCondition.Rain => "WEATHER: RAIN",
            StayBehind.Core.WeatherCondition.Fog => "WEATHER: FOG",
            StayBehind.Core.WeatherCondition.Snow => "WEATHER: SNOW",
            _ => "WEATHER: CLEAR"
        };
        _weatherStatusLabel.Text = $"{label} | LOS: {effectiveSightRange:0.#}m";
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

    public static string FormatPatrolStatusText(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "PATROL [BIVOUAC]: 0 SPOTTED | 0/0 DOWN";
        }

        int total = snapshot.Patrol.Length;
        int spotted = 0;
        int downed = 0;
        bool anyFallingBack = false;
        bool anyRunnerFleeing = false;
        for (int i = 0; i < total; i++)
        {
            var p = snapshot.Patrol[i];
            if (p.Hp <= 0)
            {
                downed++;
            }
            else if (p.Posture != StayBehind.Core.PatrolPostureKind.EscapedOffMap)
            {
                if (p.IsSpotted)
                {
                    spotted++;
                }

                if (p.Posture == StayBehind.Core.PatrolPostureKind.FallingBack)
                {
                    anyFallingBack = true;
                }
                else if (p.Posture == StayBehind.Core.PatrolPostureKind.RunningOffMap)
                {
                    anyRunnerFleeing = true;
                }
            }
        }

        int escapedCount = snapshot.EscapedRunnerIds != null ? snapshot.EscapedRunnerIds.Length : 0;
        string escapedSuffix = escapedCount > 0 ? $" [ESCAPED: {escapedCount}]" : "";

        string goalTag = FormatPatrolGoalTag(snapshot.PatrolGoal);
        if (snapshot.IsPatrolRouted)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [CLEARED]{escapedSuffix}";
        }

        if (anyRunnerFleeing)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [RUNNER FLEEING]{escapedSuffix}";
        }

        if (snapshot.PatrolFallbackState == StayBehind.Core.PatrolFallbackState.FallingBack || anyFallingBack)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [FALLBACK]{escapedSuffix}";
        }

        return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN{escapedSuffix}";
    }

    private void UpdatePatrolStatus(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (_patrolStatusLabel == null)
        {
            return;
        }

        _patrolStatusLabel.Text = FormatPatrolStatusText(snapshot);
    }

    private void UpdateQrfStatus(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (_qrfStatusLabel == null)
        {
            return;
        }

        bool show = snapshot != null && snapshot.IsQrfEnabled;
        _qrfStatusLabel.Visible = show;
        if (show)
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

    public static string FormatRelayObjectiveText(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasCommsRelay)
        {
            return "";
        }

        if (snapshot.IsRelayRigged)
        {
            return "RELAY: RIGGED — EXTRACT!";
        }

        if (snapshot.CanRigRelay)
        {
            return "RELAY: RIG CHARGES";
        }

        return "RELAY: NEED DEMO + CODES";
    }

    private void UpdateRelayObjectiveStatus(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (_relayObjectiveLabel == null)
        {
            return;
        }

        bool show = snapshot != null && snapshot.HasCommsRelay;
        _relayObjectiveLabel.Visible = show;
        if (show)
        {
            _relayObjectiveLabel.Text = FormatRelayObjectiveText(snapshot);
            Color color = snapshot.IsRelayRigged
                ? new Color(0.55f, 0.96f, 0.62f)
                : (snapshot.CanRigRelay ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.92f, 0.48f, 0.45f));
            _relayObjectiveLabel.AddThemeColorOverride("font_color", color);
        }
    }

    private void UpdateSquadRoster(StayBehind.Core.SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            for (int i = 0; i < _squadRosterRows.Length; i++)
            {
                if (_squadRosterRows[i] != null)
                {
                    _squadRosterRows[i].Visible = false;
                }
            }
            return;
        }

        string droneOp = snapshot.HasDrone ? snapshot.Drone.OperatorId : "";
        for (int i = 0; i < _squadRosterRows.Length; i++)
        {
            var row = _squadRosterRows[i];
            if (row == null)
            {
                continue;
            }

            if (i >= snapshot.Soldiers.Length)
            {
                row.Visible = false;
                continue;
            }

            var s = snapshot.Soldiers[i];
            bool isSelected = !string.IsNullOrEmpty(_selectedSoldierId) && s.Id == _selectedSoldierId;
            string marker = isSelected ? ">" : " ";
            string droneTag = !string.IsNullOrEmpty(droneOp) && s.Id == droneOp ? " [DRONE]" : "";

            if (s.Hp <= 0)
            {
                row.Text = $"{marker} {s.Id}{droneTag} | DOWN";
                row.AddThemeColorOverride("font_color", new Color(0.86f, 0.42f, 0.40f));
            }
            else
            {
                string orderTag = s.OrderKind switch
                {
                    StayBehind.Core.OrderKind.PilotDrone => "PILOT",
                    StayBehind.Core.OrderKind.MoveTo => "MOVE",
                    StayBehind.Core.OrderKind.AttackTarget => "ATK",
                    StayBehind.Core.OrderKind.ReviveAlly => "REV",
                    StayBehind.Core.OrderKind.Extract => "EXT",
                    StayBehind.Core.OrderKind.RetreatMapEdge => "RET",
                    StayBehind.Core.OrderKind.Interact => s.IsRigging ? "RIG" : (s.IsSearching ? "SRCH" : "LOOT"),
                    _ => "HOLD"
                };
                string flags = "";
                if (s.Stance == StayBehind.Core.SoldierStance.Prone) flags += " [PRONE]";
                else if (s.Stance == StayBehind.Core.SoldierStance.Kneeling) flags += " [KNEEL]";
                if (s.IsSprinting) flags += " [SPR]";
                if (s.InCover) flags += " [COV]";
                if (s.CarryingBergen) flags += " [B]";

                row.Text = $"{marker} {s.Id}{droneTag} | {FormatAmmoReadout(s)} | HP {s.Hp}/{s.RevivedCap} | {orderTag}{flags}";
                row.AddThemeColorOverride(
                    "font_color",
                    isSelected ? new Color(0.98f, 0.92f, 0.46f) : new Color(0.88f, 0.92f, 0.85f));
            }

            row.Visible = true;
        }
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

    public static string FormatBergenStatusText(bool hasBergenCache, bool canExtract)
    {
        if (!hasBergenCache)
        {
            return "BERGEN: CARRIED";
        }

        return canExtract ? "BERGEN: CACHED [EXTRACT READY]" : "BERGEN: CACHED";
    }

    private void UpdateBergenStatus(bool hasBergenCache, bool canExtract)
    {
        if (_bergenStatusLabel != null)
        {
            _bergenStatusLabel.Text = FormatBergenStatusText(hasBergenCache, canExtract);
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

        if (_selectedStanceLabel != null)
        {
            _selectedStanceLabel.Text = soldier.Stance switch
            {
                StayBehind.Core.SoldierStance.Prone => "STANCE: PRONE",
                StayBehind.Core.SoldierStance.Kneeling => "STANCE: KNEEL",
                _ => "STANCE: STAND",
            };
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

        if (_selectedAmmoLabel != null)
        {
            _selectedAmmoLabel.Text = FormatSelectedAmmoText(soldier);
        }

        if (_selectedFirstAidLabel != null)
        {
            _selectedFirstAidLabel.Text = $"FIRST AID: {snapshot.FirstAidKits}";
        }

        if (_selectedPocketLabel != null)
        {
            _selectedPocketLabel.Text = FormatPocketLootText(soldier);
        }

        if (_selectedBergenLootLabel != null)
        {
            _selectedBergenLootLabel.Text = FormatBergenLootText(soldier);
        }

        if (_selectedSearchLabel != null && _selectedSearchBar != null)
        {
            bool searching = (soldier.IsSearching || soldier.IsRigging) && soldier.InteractionDurationSeconds > 0.0f;
            _selectedSearchLabel.Visible = searching;
            _selectedSearchBar.Visible = searching;
            if (searching)
            {
                _selectedSearchLabel.Text = FormatSearchProgressText(soldier);
                float completed = Mathf.Clamp(
                    1.0f - (soldier.InteractionRemainingSeconds / Mathf.Max(0.01f, soldier.InteractionDurationSeconds)),
                    0.0f,
                    1.0f);
                _selectedSearchBar.MaxValue = 100.0;
                _selectedSearchBar.Value = completed * 100.0;
            }
            else
            {
                _selectedSearchLabel.Text = "";
                _selectedSearchBar.Value = 0.0;
            }
        }
    }

    public static string FormatCalibreLabel(RifleCalibre calibre)
    {
        return calibre switch
        {
            RifleCalibre.Ru545 => "5.45",
            _ => "5.56"
        };
    }

    public static string FormatAmmoReadout(SoldierSnapshotDto soldier)
    {
        string cal = FormatCalibreLabel(soldier.EquippedCalibre);
        string rounds = soldier.AmmoRounds <= 0 ? "DRY" : soldier.AmmoRounds.ToString();
        return $"{cal}:{rounds}";
    }

    public static string FormatSelectedAmmoText(SoldierSnapshotDto soldier)
    {
        string cal = FormatCalibreLabel(soldier.EquippedCalibre);
        string rounds = soldier.AmmoRounds <= 0 ? "DRY" : soldier.AmmoRounds.ToString();
        return $"AMMO: {cal} x {rounds}";
    }

    public static string FormatSupplyKindLabel(SupplyKind kind)
    {
        return kind switch
        {
            SupplyKind.Rations => "Rations",
            SupplyKind.Fuel => "Fuel",
            SupplyKind.Meds => "Meds",
            SupplyKind.Batteries => "Batteries",
            SupplyKind.Ammo556 => "5.56",
            SupplyKind.Ammo545 => "5.45",
            SupplyKind.Rifle545 => "5.45 Rifle",
            SupplyKind.RelayCodes => "Codes",
            SupplyKind.DemoParts => "Demo",
            _ => kind.ToString()
        };
    }

    public static string FormatSupplyBundleSummary(SupplyBundleDto[] bundles)
    {
        if (bundles == null || bundles.Length == 0)
        {
            return "Empty";
        }

        var parts = new string[bundles.Length];
        for (int i = 0; i < bundles.Length; i++)
        {
            parts[i] = $"{bundles[i].Quantity}x {FormatSupplyKindLabel(bundles[i].Kind)}";
        }

        return string.Join(", ", parts);
    }

    public static string FormatStashLootText(SimulationSnapshotDto snapshot)
    {
        var bundles = snapshot?.CachedBergenLoot;
        return $"STASH LOOT: {FormatSupplyBundleSummary(bundles)}";
    }

    public static string FormatPocketLootText(SoldierSnapshotDto soldier)
    {
        return soldier.HasPocketItem
            ? $"POCKET: {soldier.PocketItem.Quantity}x {FormatSupplyKindLabel(soldier.PocketItem.Kind)}"
            : "POCKET: EMPTY";
    }

    public static string FormatBergenLootText(SoldierSnapshotDto soldier)
    {
        if (!soldier.CarryingBergen)
        {
            return "BERGEN LOOT: FIGHTING ORDER";
        }

        var bundles = soldier.CarriedBergenLoot ?? System.Array.Empty<SupplyBundleDto>();
        return $"BERGEN LOOT ({bundles.Length}/{Logistics.BergenSlotCapacity}): {FormatSupplyBundleSummary(bundles)}";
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

    private void UpdateStashLootStatus(SimulationSnapshotDto snapshot)
    {
        if (_stashLootLabel != null)
        {
            _stashLootLabel.Text = FormatStashLootText(snapshot);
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
