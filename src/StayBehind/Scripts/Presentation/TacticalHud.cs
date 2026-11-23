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
            _commandController.ScrubSortiePromptChanged += OnScrubSortiePromptChanged;
            SyncSelectedSoldiersFromController(_commandController.SelectedSoldierId);
            _isGrenadeTargetingMode = _commandController.IsGrenadeTargetingMode;
            UpdateScrubSortieBanner(_commandController.IsScrubSortiePromptOpen);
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
            _simulationHost.HeadworksGateBlocked += OnHeadworksGateBlocked;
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
        UnbindGroupSelectionNodes();
        UnbindScrubSortieNodes();
        if (_returnToHideoutButton != null) _returnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_retreatReturnToHideoutButton != null) _retreatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_scatterReturnToHideoutButton != null) _scatterReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;
        if (_defeatReturnToHideoutButton != null) _defeatReturnToHideoutButton.Pressed -= OnReturnToHideoutPressed;

        if (_commandController != null)
        {
            _commandController.SelectionChanged -= OnSelectionChanged;
            _commandController.GrenadeTargetingModeChanged -= OnGrenadeTargetingModeChanged;
            _commandController.ScrubSortiePromptChanged -= OnScrubSortiePromptChanged;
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
            _simulationHost.HeadworksGateBlocked -= OnHeadworksGateBlocked;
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
        SyncScrubSortieBannerWithSnapshot(snapshot);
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
        UpdateWeatherStatus(snapshot);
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
