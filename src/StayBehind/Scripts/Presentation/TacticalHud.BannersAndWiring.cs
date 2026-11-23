using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    private void BindBannerAndReturnNodes()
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
        BindScrubSortieNodes();
    }

    private void BindSelectedCardAndRosterNodes()
    {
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
        BindKitBarNodes();
        BindGroupSelectionNodes();
    }

    private void InitializeDefaultHudState()
    {
        UpdatePauseBanner(false);
        UpdateBanner(_qrfCountdownBanner, false);
        UpdateBanner(_patrolRoutedBanner, false);
        UpdateBanner(_scrubSortieBanner, false);
        UpdateBanner(_squadWipedBanner, false);
        UpdateBanner(_missionCompleteBanner, false);
        UpdateBanner(_squadRetreatedBanner, false);
        UpdateBanner(_squadScatteredBanner, false);
        UpdateReturnToHideoutButtons(false, MissionOutcomeKind.InProgress);
        UpdateBergenStatus(false, false);
        UpdateFirstAidStatus(Combat.DefaultFirstAidKits);
        UpdateDroneStatus(null);
        UpdateWeatherStatus(null);
        UpdatePatrolStatus(null);
        UpdateQrfStatus(null);
        UpdateRelayObjectiveStatus(null);
        UpdateRoeStatus(SquadRoe.WeaponsTight);
        UpdateSquadRoster(null);
        UpdateSelectedSoldierCard(null);
    }

    public override void _Process(double delta)
    {
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            TickHeadworksGateBlockedNotice((float)delta);
            ProcessHudBanner(delta);
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("TacticalHud._Process", t0);
        }
    }

    private void ProcessHudBanner(double delta)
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

        bool shouldPulse = _isQrfWaveActive || _qrfTriggerFlashRemainingSeconds > 0.0f || IsQrfCountdownCritical(_qrfLastRemainingSeconds);
        float pulseFactor = 0.0f;
        if (shouldPulse)
        {
            float frequencyHz = (_isQrfWaveActive || _qrfLastRemainingSeconds <= QrfFinalUrgencyThresholdSeconds) ? 3.2f : 1.8f;
            _qrfPulsePhaseSeconds += dt * frequencyHz * Mathf.Tau;
            pulseFactor = 0.5f + (0.5f * Mathf.Sin(_qrfPulsePhaseSeconds));
        }
        else
        {
            _qrfPulsePhaseSeconds = 0.0f;
        }

        ApplyQrfCountdownBannerStyle(_qrfLastRemainingSeconds, pulseFactor);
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
        SyncSelectedSoldiersFromController(actorId);
        if (_simulationHost != null)
        {
            var snapshot = _simulationHost.CurrentSnapshot;
            UpdateSquadRoster(snapshot);
            UpdateSelectedSoldierCard(snapshot);
        }
    }

    private void OnGrenadeTargetingModeChanged(bool enabled)
    {
        _isGrenadeTargetingMode = enabled;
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

    private void UpdateQrfStatus(SimulationSnapshotDto snapshot)
    {
        bool isWaveActive = snapshot != null && (snapshot.IsQrfWaveActive || snapshot.QrfPhase == QrfPhaseKind.WaveActive);

        if (_qrfStatusLabel != null)
        {
            bool showLeft = snapshot != null && snapshot.IsQrfEnabled;
            _qrfStatusLabel.Visible = showLeft;
            if (showLeft)
            {
                _qrfStatusLabel.Text = FormatQrfStatusText(snapshot);
                Color color = isWaveActive || (snapshot.HasQrfTimer && snapshot.QrfRemainingSeconds <= 20.0f)
                    ? new Color(0.98f, 0.38f, 0.34f)
                    : !snapshot.HasQrfTimer
                        ? (snapshot.HasSiteRadioConfirmTimer
                            ? new Color(0.98f, 0.56f, 0.24f)
                            : new Color(0.58f, 0.88f, 0.68f))
                        : new Color(0.98f, 0.82f, 0.38f);
                _qrfStatusLabel.AddThemeColorOverride("font_color", color);
            }
        }

        bool showTopBanner = ShouldShowQrfCountdownBanner(snapshot);
        if (!showTopBanner)
        {
            _isQrfWaveActive = false;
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

        bool enteredWaveActive = isWaveActive && !_isQrfWaveActive;
        _isQrfWaveActive = isWaveActive;
        _qrfLastRemainingSeconds = Mathf.Max(0.0f, snapshot.QrfRemainingSeconds);
        if (enteredWaveActive)
        {
            _qrfTotalDurationSeconds = Mathf.Max(1.0f, _qrfLastRemainingSeconds);
        }
        else if (_qrfTotalDurationSeconds <= 0.0f || _qrfLastRemainingSeconds > _qrfTotalDurationSeconds)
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

    private void UpdateMissionCompleteBanner(bool visible, int extractedCount, int lostCount)
    {
        UpdateBanner(_missionCompleteBanner, visible);
        if (visible)
        {
            ApplyExtractionBannerTierStyle(SortieExtractionTier.MissionComplete);
            if (_extractionSummaryLabel != null)
            {
                _extractionSummaryLabel.Text = $"EXTRACTED: {extractedCount} | LOST: {lostCount}";
            }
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
