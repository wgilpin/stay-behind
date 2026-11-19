using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;

namespace StayBehind.Presentation;

public partial class HideoutScreenController
{
    private void BindUiNodesAndSignals()
    {
        _dayHeaderLabel = GetNodeOrNull<Label>(DayHeaderLabelPath);
        _weatherLabel = GetNodeOrNull<Label>(WeatherLabelPath);
        _targetSiteLabel = GetNodeOrNull<Label>(TargetSiteLabelPath);
        _cycleTargetSiteButton = GetNodeOrNull<Button>(CycleTargetSiteButtonPath);
        _firstAidLabel = GetNodeOrNull<Label>(FirstAidLabelPath);
        _parishAlertLabel = GetNodeOrNull<Label>(ParishAlertLabelPath);
        _hideoutCompromiseLabel = GetNodeOrNull<Label>(HideoutCompromiseLabelPath);
        _sitePressureLabel = GetNodeOrNull<Label>(SitePressureLabelPath);
        _siteLootIntelLabel = GetNodeOrNull<Label>(SiteLootIntelLabelPath);
        _stockpileSummaryLabel = GetNodeOrNull<Label>(StockpileSummaryLabelPath);
        _demolitionStatusLabel = GetNodeOrNull<Label>(DemolitionStatusLabelPath);
        _droneChargeLabel = GetNodeOrNull<Label>(DroneChargeLabelPath);
        _relocationStatusLabel = GetNodeOrNull<Label>(RelocationStatusLabelPath);

        var rosterList = GetNodeOrNull<Node>(RosterListPath);
        for (int i = 0; i < _rosterRows.Length; i++)
        {
            _rosterRows[i] = rosterList?.GetNodeOrNull<Label>($"RosterSlot{i}/RosterRow{i}")
                ?? rosterList?.GetNodeOrNull<Label>($"RosterRow{i}");
            _readinessLabels[i] = rosterList?.GetNodeOrNull<Label>($"RosterSlot{i}/ReadinessLabel{i}");
            _calibreButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/CalibreButton{i}");
            if (_calibreButtons[i] != null)
            {
                int slotIndex = i;
                _calibreButtons[i].Pressed += () => ToggleSoldierCalibre(slotIndex);
            }

            _treatButtons[i] = rosterList?.GetNodeOrNull<Button>($"RosterSlot{i}/TreatSoldierButton{i}");
            if (_treatButtons[i] != null)
            {
                int slotIndex = i;
                _treatButtons[i].Toggled += pressed =>
                {
                    if (!_suppressToggleEvents)
                    {
                        SetTreatSoldier(slotIndex, pressed);
                    }
                };
            }
        }

        BindLoadoutUiNodesAndSignals(rosterList);

        _cookHotMealToggle = GetNodeOrNull<CheckBox>(CookHotMealTogglePath);
        _dryKitToggle = GetNodeOrNull<CheckBox>(DryKitTogglePath);
        _chargeDroneToggle = GetNodeOrNull<CheckBox>(ChargeDroneTogglePath);
        _radioOffButton = GetNodeOrNull<Button>(RadioOffButtonPath);
        _radioListenButton = GetNodeOrNull<Button>(RadioListenButtonPath);
        _radioTransmitButton = GetNodeOrNull<Button>(RadioTransmitButtonPath);
        _signaturePreviewLabel = GetNodeOrNull<Label>(SignaturePreviewLabelPath);
        _restDayButton = GetNodeOrNull<Button>(RestDayButtonPath);
        _commitDayButton = GetNodeOrNull<Button>(CommitDayButtonPath);
        _relocateHideoutButton = GetNodeOrNull<Button>(RelocateHideoutButtonPath);
        _launchRaidButton = GetNodeOrNull<Button>(LaunchRaidButtonPath);
        _bugOutBanner = GetNodeOrNull<Control>(BugOutBannerPath);
        _bugOutBannerLabel = GetNodeOrNull<Label>(BugOutBannerLabelPath);
        _operationFailedBanner = GetNodeOrNull<Control>(OperationFailedBannerPath);
        _operationFailedLabel = GetNodeOrNull<Label>(OperationFailedLabelPath);
        _newOperationButton = GetNodeOrNull<Button>(NewOperationButtonPath);
        _operationVictoryBanner = GetNodeOrNull<Control>(OperationVictoryBannerPath);
        _operationVictoryLabel = GetNodeOrNull<Label>(OperationVictoryLabelPath);
        _victoryNewOperationButton = GetNodeOrNull<Button>(VictoryNewOperationButtonPath);

        if (_cookHotMealToggle != null)
        {
            _cookHotMealToggle.Toggled += pressed => { if (!_suppressToggleEvents) SetCookHotMeal(pressed); };
        }

        if (_dryKitToggle != null)
        {
            _dryKitToggle.Toggled += pressed => { if (!_suppressToggleEvents) SetDryKit(pressed); };
        }

        if (_chargeDroneToggle != null)
        {
            _chargeDroneToggle.Toggled += pressed => { if (!_suppressToggleEvents) SetChargeDrone(pressed); };
        }

        if (_radioOffButton != null)
        {
            _radioOffButton.Pressed += () => { if (!_suppressToggleEvents) SetRadioMode(RadioMode.RadioOff); };
        }

        if (_radioListenButton != null)
        {
            _radioListenButton.Pressed += () => { if (!_suppressToggleEvents) SetRadioMode(RadioMode.RadioListen); };
        }

        if (_radioTransmitButton != null)
        {
            _radioTransmitButton.Pressed += () => { if (!_suppressToggleEvents) SetRadioMode(RadioMode.RadioTransmit); };
        }

        if (_restDayButton != null)
        {
            _restDayButton.Pressed += OnRestDayPressed;
        }

        if (_commitDayButton != null)
        {
            _commitDayButton.Pressed += OnCommitDayPressed;
        }

        if (_relocateHideoutButton != null)
        {
            _relocateHideoutButton.Pressed += OnRelocateHideoutPressed;
        }

        if (_launchRaidButton != null)
        {
            _launchRaidButton.Pressed += OnLaunchRaidPressed;
        }

        if (_cycleTargetSiteButton != null)
        {
            _cycleTargetSiteButton.Pressed += OnCycleTargetSitePressed;
        }

        if (_newOperationButton != null)
        {
            _newOperationButton.Pressed += OnNewOperationPressed;
        }

        if (_victoryNewOperationButton != null)
        {
            _victoryNewOperationButton.Pressed += OnNewOperationPressed;
        }
    }

    private void ApplyThreatAndIntelLabels(OperationSnapshotDto snapshot, HideoutViewModel vm)
    {
        if (_dayHeaderLabel != null)
        {
            _dayHeaderLabel.Text = vm.DayHeaderText;
        }

        if (_weatherLabel != null)
        {
            _weatherLabel.Text = vm.WeatherText;
        }

        if (_targetSiteLabel != null)
        {
            _targetSiteLabel.Text = vm.TargetSiteText;
        }

        if (_firstAidLabel != null)
        {
            _firstAidLabel.Text = vm.FirstAidText;
        }

        if (_parishAlertLabel != null)
        {
            _parishAlertLabel.Text = vm.ParishAlertText;
            int alert = snapshot?.ParishAlert ?? 0;
            _parishAlertLabel.AddThemeColorOverride("font_color", ThreatToneColor(alert, 25, 60));
        }

        if (_hideoutCompromiseLabel != null)
        {
            _hideoutCompromiseLabel.Text = vm.HideoutCompromiseText;
            int compromise = snapshot?.HideoutCompromise ?? 0;
            _hideoutCompromiseLabel.AddThemeColorOverride("font_color", ThreatToneColor(compromise, 30, 65));
        }

        if (_sitePressureLabel != null)
        {
            _sitePressureLabel.Text = vm.SitePressureText;
        }

        if (_siteLootIntelLabel != null)
        {
            _siteLootIntelLabel.Text = vm.SiteLootIntelText;
        }

        if (_stockpileSummaryLabel != null)
        {
            _stockpileSummaryLabel.Text = vm.StockpileSummaryText;
        }

        if (_demolitionStatusLabel != null)
        {
            _demolitionStatusLabel.Text = vm.DemolitionStatusText;
            _demolitionStatusLabel.AddThemeColorOverride(
                "font_color",
                vm.IsDemolitionReady ? new Color(0.52f, 0.94f, 0.58f) : new Color(0.95f, 0.82f, 0.48f));
        }

        if (_droneChargeLabel != null)
        {
            _droneChargeLabel.Text = vm.DroneChargeText;
        }

        if (_relocationStatusLabel != null)
        {
            _relocationStatusLabel.Text = vm.RelocationCarryText;
            _relocationStatusLabel.AddThemeColorOverride(
                "font_color",
                vm.IsRelocationOverflow ? new Color(0.96f, 0.78f, 0.36f) : new Color(0.78f, 0.86f, 0.76f));
        }

        if (_signaturePreviewLabel != null)
        {
            _signaturePreviewLabel.Text = vm.SignaturePreviewText;
            _signaturePreviewLabel.AddThemeColorOverride(
                "font_color",
                vm.WillTriggerBugOut ? new Color(0.96f, 0.36f, 0.34f) : new Color(0.88f, 0.92f, 0.85f));
        }
    }

    private void ApplyDayPlanToggleStates(HideoutViewModel vm)
    {
        _suppressToggleEvents = true;
        try
        {
            if (_cookHotMealToggle != null)
            {
                _cookHotMealToggle.ButtonPressed = vm.CookHotMealChecked;
                _cookHotMealToggle.Disabled = !vm.CanCookHotMeal;
            }

            if (_dryKitToggle != null)
            {
                _dryKitToggle.ButtonPressed = vm.DryKitChecked;
                _dryKitToggle.Disabled = !vm.CanDryKit;
            }

            if (_chargeDroneToggle != null)
            {
                _chargeDroneToggle.ButtonPressed = vm.ChargeDroneChecked;
                _chargeDroneToggle.Disabled = !vm.CanChargeDrone;
            }

            if (_radioOffButton != null)
            {
                _radioOffButton.ButtonPressed = vm.SelectedRadioMode == RadioMode.RadioOff;
                _radioOffButton.Disabled = !vm.CanSelectRadio;
            }

            if (_radioListenButton != null)
            {
                _radioListenButton.ButtonPressed = vm.SelectedRadioMode == RadioMode.RadioListen;
                _radioListenButton.Disabled = !vm.CanSelectRadio;
            }

            if (_radioTransmitButton != null)
            {
                _radioTransmitButton.ButtonPressed = vm.SelectedRadioMode == RadioMode.RadioTransmit;
                _radioTransmitButton.Disabled = !vm.CanSelectRadio;
            }
        }
        finally
        {
            _suppressToggleEvents = false;
        }
    }

    private void ApplyRosterAndActionBarStates(OperationSnapshotDto snapshot, HideoutViewModel vm)
    {
        for (int i = 0; i < _rosterRows.Length; i++)
        {
            var row = _rosterRows[i];
            if (row != null)
            {
                if (i < vm.RosterRows.Length)
                {
                    row.Text = vm.RosterRows[i];
                    bool isDead = snapshot != null && i < snapshot.Roster.Length && (snapshot.Roster[i].IsDead || snapshot.Roster[i].Hp <= 0);
                    row.AddThemeColorOverride(
                        "font_color",
                        isDead ? new Color(0.86f, 0.42f, 0.40f) : new Color(0.88f, 0.92f, 0.85f));
                    row.Visible = true;
                }
                else
                {
                    row.Visible = false;
                }
            }

            var readinessLabel = _readinessLabels[i];
            if (readinessLabel != null)
            {
                if (i < vm.RosterReadinessRows.Length)
                {
                    readinessLabel.Text = vm.RosterReadinessRows[i];
                    readinessLabel.Visible = true;
                }
                else
                {
                    readinessLabel.Visible = false;
                }
            }

            var btn = _calibreButtons[i];
            if (btn != null)
            {
                if (i < vm.CalibreButtonTexts.Length)
                {
                    btn.Text = vm.CalibreButtonTexts[i];
                    btn.Disabled = i >= vm.CalibreButtonEnabled.Length || !vm.CalibreButtonEnabled[i];
                    btn.Visible = true;
                }
                else
                {
                    btn.Visible = false;
                }
            }

            var treatBtn = _treatButtons[i];
            if (treatBtn != null)
            {
                if (i < vm.TreatButtonTexts.Length)
                {
                    _suppressToggleEvents = true;
                    try
                    {
                        treatBtn.Text = vm.TreatButtonTexts[i];
                        treatBtn.ButtonPressed = i < vm.TreatButtonChecked.Length && vm.TreatButtonChecked[i];
                        treatBtn.Disabled = i >= vm.TreatButtonEnabled.Length || !vm.TreatButtonEnabled[i];
                        treatBtn.Visible = true;
                    }
                    finally
                    {
                        _suppressToggleEvents = false;
                    }
                }
                else
                {
                    treatBtn.Visible = false;
                }
            }
        }

        ApplyLoadoutButtonStates(vm);

        if (_bugOutBanner != null)
        {
            _bugOutBanner.Visible = vm.IsBugOutBannerVisible;
        }

        if (_bugOutBannerLabel != null)
        {
            _bugOutBannerLabel.Text = vm.BugOutBannerText;
        }

        if (_operationFailedBanner != null)
        {
            _operationFailedBanner.Visible = vm.IsDefeatBannerVisible;
        }

        if (_operationFailedLabel != null)
        {
            _operationFailedLabel.Text = vm.DefeatBannerText;
        }

        if (_operationVictoryBanner != null)
        {
            _operationVictoryBanner.Visible = vm.IsVictoryBannerVisible;
        }

        if (_operationVictoryLabel != null)
        {
            _operationVictoryLabel.Text = vm.VictoryBannerText;
        }

        if (_restDayButton != null)
        {
            _restDayButton.Disabled = !vm.CanRestOrLaunch;
        }

        if (_commitDayButton != null)
        {
            _commitDayButton.Disabled = !vm.CanCommitDayPlan;
        }

        if (_relocateHideoutButton != null)
        {
            _relocateHideoutButton.Disabled = !vm.CanRelocate;
        }

        if (_launchRaidButton != null)
        {
            _launchRaidButton.Disabled = !vm.CanRestOrLaunch;
        }

        if (_cycleTargetSiteButton != null)
        {
            _cycleTargetSiteButton.Visible = vm.CanCycleTargetSite;
            _cycleTargetSiteButton.Disabled = !vm.CanRestOrLaunch || !vm.CanCycleTargetSite;
        }
    }
}
