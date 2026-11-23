using Godot;
using StayBehind.Core;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    private void EnsureQrfCountdownStyles()
    {
        if (_qrfCountdownPanelStyle == null)
        {
            _qrfCountdownPanelStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.17f, 0.10f, 0.03f, 0.94f),
                BorderWidthLeft = 3,
                BorderWidthTop = 3,
                BorderWidthRight = 3,
                BorderWidthBottom = 3,
                BorderColor = new Color(0.98f, 0.72f, 0.20f, 0.98f),
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomRight = 6,
                CornerRadiusBottomLeft = 6,
            };
        }

        if (_qrfCountdownFillStyle == null)
        {
            _qrfCountdownFillStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.96f, 0.72f, 0.22f, 0.96f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
            };
        }
    }

    private void ApplyQrfCountdownBannerStyle(float remainingSeconds, float pulseFactor)
    {
        EnsureQrfCountdownStyles();
        bool critical = _isQrfWaveActive || IsQrfCountdownCritical(remainingSeconds);

        Color baseBg = critical
            ? new Color(0.22f, 0.05f, 0.05f, 0.95f)
            : new Color(0.17f, 0.10f, 0.03f, 0.94f);
        Color accentBg = critical
            ? new Color(0.34f, 0.07f, 0.07f, 0.97f)
            : new Color(0.27f, 0.16f, 0.04f, 0.96f);

        Color baseBorder = critical
            ? new Color(1.0f, 0.30f, 0.26f, 1.0f)
            : new Color(0.98f, 0.72f, 0.20f, 0.98f);
        Color accentBorder = critical
            ? new Color(1.0f, 0.84f, 0.78f, 1.0f)
            : new Color(1.0f, 0.92f, 0.56f, 1.0f);

        Color headerColor = critical
            ? baseBorder.Lerp(accentBorder, pulseFactor * 0.65f)
            : new Color(1.0f, 0.78f, 0.32f);
        Color timerColor = critical
            ? new Color(1.0f, 0.36f, 0.32f).Lerp(new Color(1.0f, 0.92f, 0.88f), pulseFactor)
            : new Color(1.0f, 0.92f, 0.44f).Lerp(new Color(1.0f, 0.98f, 0.78f), pulseFactor);
        Color barFillColor = critical
            ? new Color(0.98f, 0.30f, 0.26f, 0.98f)
            : new Color(0.96f, 0.72f, 0.22f, 0.96f);

        _qrfCountdownPanelStyle.BgColor = baseBg.Lerp(accentBg, pulseFactor);
        _qrfCountdownPanelStyle.BorderColor = baseBorder.Lerp(accentBorder, pulseFactor);
        _qrfCountdownFillStyle.BgColor = barFillColor;

        if (_qrfCountdownBanner is PanelContainer panel)
        {
            panel.AddThemeStyleboxOverride("panel", _qrfCountdownPanelStyle);
        }

        _qrfCountdownHeaderLabel?.AddThemeColorOverride("font_color", headerColor);
        _qrfCountdownTimerLabel?.AddThemeColorOverride("font_color", timerColor);
        _qrfCountdownBar?.AddThemeStyleboxOverride("fill", _qrfCountdownFillStyle);
    }

    public static string FormatWeatherAndClockStatus(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return $"WEATHER: CLEAR | 22:00 | LOS: {Simulation.DefaultMaxSightRange:0.#}m";
        }

        string label = snapshot.Weather switch
        {
            WeatherCondition.Rain => "WEATHER: RAIN",
            WeatherCondition.Fog => "WEATHER: FOG",
            WeatherCondition.Snow => "WEATHER: SNOW",
            _ => "WEATHER: CLEAR"
        };
        string clockText = string.IsNullOrWhiteSpace(snapshot.ClockText)
            ? NightClock.formatClock24h(snapshot.NightMinutes)
            : snapshot.ClockText;
        string clockWithTag = NightClock.formatClockWithLight(clockText, snapshot.DawnLightLevel);
        return $"{label} | {clockWithTag} | LOS: {snapshot.EffectiveSightRange:0.#}m";
    }

    private void UpdateWeatherStatus(SimulationSnapshotDto snapshot)
    {
        if (_weatherStatusLabel == null)
        {
            return;
        }

        _weatherStatusLabel.Text = FormatWeatherAndClockStatus(snapshot);
    }

    private void UpdatePatrolStatus(SimulationSnapshotDto snapshot)
    {
        if (_patrolStatusLabel == null)
        {
            return;
        }

        _patrolStatusLabel.Text = FormatPatrolStatusText(snapshot);
        if (snapshot != null && snapshot.HasSiteRadioConfirmTimer)
        {
            _patrolStatusLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.62f, 0.26f));
        }
        else
        {
            _patrolStatusLabel.AddThemeColorOverride("font_color", new Color(0.90f, 0.92f, 0.86f));
        }
    }

    private void UpdateRelayObjectiveStatus(SimulationSnapshotDto snapshot)
    {
        if (_relayObjectiveLabel == null)
        {
            return;
        }

        bool isParish = snapshot != null && ParishIds.isParishSiteId(snapshot.SiteId);
        bool gateBlockedActive = _headworksGateBlockedRemainingSeconds > 0.0f;
        bool show = snapshot != null && (snapshot.HasCommsRelay || isParish || gateBlockedActive);
        _relayObjectiveLabel.Visible = show;
        if (show)
        {
            if (gateBlockedActive)
            {
                _relayObjectiveLabel.Text = _headworksGateBlockedNoticeText;
                _relayObjectiveLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.36f, 0.34f));
                return;
            }

            _relayObjectiveLabel.Text = FormatRelayObjectiveText(snapshot);
            Color color = isParish
                ? (IsHeadworksDestroyed(snapshot)
                    ? new Color(0.55f, 0.96f, 0.62f)
                    : (snapshot.IsHeadworksVulnerable ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.92f, 0.48f, 0.45f)))
                : (snapshot.IsRelayRigged
                    ? new Color(0.55f, 0.96f, 0.62f)
                    : (snapshot.CanRigRelay ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.92f, 0.48f, 0.45f)));
            _relayObjectiveLabel.AddThemeColorOverride("font_color", color);
        }
    }

    private void UpdateSquadRoster(SimulationSnapshotDto snapshot)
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
            bool isSelected =
                s.Hp > 0 &&
                (IsRosterSoldierSelected(_selectedSoldierIds, s.Id) ||
                 (!string.IsNullOrEmpty(_selectedSoldierId) && s.Id == _selectedSoldierId));
            row.Text = FormatSquadRosterRowText(s, isSelected, droneOp);
            row.AddThemeColorOverride(
                "font_color",
                s.Hp <= 0
                    ? new Color(0.86f, 0.42f, 0.40f)
                    : (isSelected ? new Color(0.98f, 0.92f, 0.46f) : new Color(0.88f, 0.92f, 0.85f)));

            row.Visible = true;
        }

        UpdateSelectAllSquadButtonHighlight(snapshot);
    }

    private void UpdateFirstAidStatus(int kits)
    {
        if (_firstAidLabel != null)
        {
            _firstAidLabel.Text = $"FIRST AID: {kits}";
        }
    }

    private void UpdateDroneStatus(SimulationSnapshotDto snapshot)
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
                DroneFlightMode.Piloted => "DRONE: PILOTED",
                DroneFlightMode.HoverLocked => "DRONE: HOVER-LOCKED",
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

    private void UpdateSelectedSoldierCard(SimulationSnapshotDto snapshot)
    {
        _kitBarSnapshot = snapshot;
        if (_selectedSoldierCard == null)
        {
            return;
        }

        if (snapshot != null && TryApplyGroupSelectedSoldierCard(snapshot))
        {
            return;
        }

        if (snapshot == null || string.IsNullOrEmpty(_selectedSoldierId))
        {
            _selectedSoldierCard.Visible = false;
            UpdateSelectedKitBar(null);
            return;
        }

        SoldierSnapshotDto? found = null;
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
            UpdateSelectedKitBar(null);
            return;
        }

        var soldier = found.Value;
        _selectedSoldierCard.Visible = true;
        UpdateSelectedKitBar(soldier);

        if (_selectedNameLabel != null)
        {
            _selectedNameLabel.Text = FormatSelectedSoldierHeaderText(soldier);
        }

        if (_selectedStanceLabel != null)
        {
            _selectedStanceLabel.Text = FormatSoldierStanceLabel(soldier.Stance);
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
            _selectedBergenLabel.Text = FormatSelectedBergenStatusText(snapshot.HasBergenCache, snapshot.Outcome);
        }

        if (_selectedAmmoLabel != null)
        {
            _selectedAmmoLabel.Text = FormatSelectedAmmoText(soldier);
        }

        if (_selectedFirstAidLabel != null)
        {
            _selectedFirstAidLabel.Text = FormatFirstAidAndGrenadesText(snapshot.FirstAidKits, soldier, _isGrenadeTargetingMode);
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
            bool searching = (soldier.IsSearching || soldier.IsRigging || soldier.IsBreaching) && soldier.InteractionDurationSeconds > 0.0f;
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

    private void UpdateStashLootStatus(SimulationSnapshotDto snapshot)
    {
        if (_stashLootLabel != null)
        {
            _stashLootLabel.Text = FormatStashLootText(snapshot);
        }
    }

    private void UpdateWoodlandExtractionStatus(SimulationSnapshotDto snapshot)
    {
        if (_bergenStatusLabel != null && snapshot != null)
        {
            _bergenStatusLabel.Text = FormatSquadExtractionStatusText(snapshot);
        }
    }

    private void UpdateMissionCompleteBanner(SimulationSnapshotDto snapshot)
    {
        bool visible = snapshot != null && snapshot.Outcome == MissionOutcomeKind.Victory;
        UpdateBanner(_missionCompleteBanner, visible);
        if (visible)
        {
            ApplyExtractionBannerTierStyle(snapshot.ExtractionTier);
            if (_extractionSummaryLabel != null)
            {
                _extractionSummaryLabel.Text = FormatVictoryExtractionSummaryText(snapshot);
            }
        }
    }
}
