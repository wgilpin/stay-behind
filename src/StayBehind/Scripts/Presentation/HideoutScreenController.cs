using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// 2D Hideout screen presenter bound to the <see cref="OperationSession"/> autoload.
/// </summary>
public partial class HideoutScreenController : Control
{
    [Export]
    public NodePath DayHeaderLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/DayHeaderLabel");

    [Export]
    public NodePath WeatherLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/WeatherLabel");

    [Export]
    public NodePath TargetSiteLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BriefingRow/TargetSiteLabel");

    [Export]
    public NodePath CycleTargetSiteButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BriefingRow/CycleTargetSiteButton");

    [Export]
    public NodePath FirstAidLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BriefingRow/FirstAidLabel");

    [Export]
    public NodePath ParishAlertLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/ThreatRow/ParishAlertLabel");

    [Export]
    public NodePath HideoutCompromiseLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/ThreatRow/HideoutCompromiseLabel");

    [Export]
    public NodePath SitePressureLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/SitePressureLabel");

    [Export]
    public NodePath SiteLootIntelLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/SiteLootIntelLabel");

    [Export]
    public NodePath StockpileSummaryLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/StockpileSummaryLabel");

    [Export]
    public NodePath DemolitionStatusLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/DemolitionStatusLabel");

    [Export]
    public NodePath DroneChargeLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/DroneChargeLabel");

    [Export]
    public NodePath RelocationStatusLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/RelocationStatusLabel");

    [Export]
    public NodePath RosterListPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/RosterPanel/MarginContainer/RosterList");

    [Export]
    public NodePath CookHotMealTogglePath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/TaskToggleRow/CookHotMealToggle");

    [Export]
    public NodePath DryKitTogglePath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/TaskToggleRow/DryKitToggle");

    [Export]
    public NodePath ChargeDroneTogglePath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/TaskToggleRow/ChargeDroneToggle");

    [Export]
    public NodePath RadioOffButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/RadioRow/RadioOffButton");

    [Export]
    public NodePath RadioListenButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/RadioRow/RadioListenButton");

    [Export]
    public NodePath RadioTransmitButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/RadioRow/RadioTransmitButton");

    [Export]
    public NodePath SignaturePreviewLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/SignaturePreviewLabel");

    [Export]
    public NodePath RestDayButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RestDayButton");

    [Export]
    public NodePath CommitDayButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/CommitDayButton");

    [Export]
    public NodePath RelocateHideoutButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RelocateHideoutButton");

    [Export]
    public NodePath LaunchRaidButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/LaunchRaidButton");

    [Export]
    public NodePath BugOutBannerPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BugOutBanner");

    [Export]
    public NodePath BugOutBannerLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/BugOutBanner/MarginContainer/BugOutBannerLabel");

    [Export]
    public NodePath OperationFailedBannerPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner");

    [Export]
    public NodePath NewOperationButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/NewOperationButton");

    [Export]
    public NodePath OperationVictoryBannerPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner");

    [Export]
    public NodePath VictoryNewOperationButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner/MarginContainer/BannerStack/VictoryNewOperationButton");

    private OperationSession _operationSession;
    private HideoutDayPlan _dayPlan = HideoutDayPlan.Empty;
    private bool _suppressToggleEvents;
    private int _lastObservedDay = -1;
    private Label _dayHeaderLabel;
    private Label _weatherLabel;
    private Label _targetSiteLabel;
    private Button _cycleTargetSiteButton;
    private Label _firstAidLabel;
    private Label _parishAlertLabel;
    private Label _hideoutCompromiseLabel;
    private Label _sitePressureLabel;
    private Label _siteLootIntelLabel;
    private Label _stockpileSummaryLabel;
    private Label _demolitionStatusLabel;
    private Label _droneChargeLabel;
    private Label _relocationStatusLabel;
    private readonly Label[] _rosterRows = new Label[4];
    private readonly Label[] _readinessLabels = new Label[4];
    private readonly Button[] _calibreButtons = new Button[4];
    private readonly Button[] _treatButtons = new Button[4];
    private CheckBox _cookHotMealToggle;
    private CheckBox _dryKitToggle;
    private CheckBox _chargeDroneToggle;
    private Button _radioOffButton;
    private Button _radioListenButton;
    private Button _radioTransmitButton;
    private Label _signaturePreviewLabel;
    private Button _restDayButton;
    private Button _commitDayButton;
    private Button _relocateHideoutButton;
    private Button _launchRaidButton;
    private Control _bugOutBanner;
    private Label _bugOutBannerLabel;
    private Control _operationFailedBanner;
    private Button _newOperationButton;
    private Control _operationVictoryBanner;
    private Button _victoryNewOperationButton;

    public HideoutDayPlan CurrentDayPlan => _dayPlan;

    public override void _Ready()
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
        _newOperationButton = GetNodeOrNull<Button>(NewOperationButtonPath);
        _operationVictoryBanner = GetNodeOrNull<Control>(OperationVictoryBannerPath);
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

        _operationSession = ResolveOperationSession();
        if (_operationSession != null)
        {
            _operationSession.OperationChanged += OnOperationChanged;
            ApplySnapshot(_operationSession.CurrentSnapshot);
        }
        else
        {
            ApplySnapshot(Interop.ToOperationSnapshot(Interop.CreateNewOperation()));
        }
    }

    public override void _ExitTree()
    {
        if (_operationSession != null)
        {
            _operationSession.OperationChanged -= OnOperationChanged;
        }
    }

    public OperationSnapshotDto RestDayColdAndDark()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        _dayPlan = HideoutDayPlan.Empty;
        var snapshot = session.RestDayColdAndDark();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public void SetCookHotMeal(bool enabled)
    {
        _dayPlan = Interop.SetPlanStoveTasks(_dayPlan, enabled, _dayPlan.DryKit, _dayPlan.ChargeDrone);
        RefreshCurrentSnapshot();
    }

    public void SetDryKit(bool enabled)
    {
        _dayPlan = Interop.SetPlanStoveTasks(_dayPlan, _dayPlan.CookHotMeal, enabled, _dayPlan.ChargeDrone);
        RefreshCurrentSnapshot();
    }

    public void SetChargeDrone(bool enabled)
    {
        _dayPlan = Interop.SetPlanStoveTasks(_dayPlan, _dayPlan.CookHotMeal, _dayPlan.DryKit, enabled);
        RefreshCurrentSnapshot();
    }

    public void SetTreatSoldier(int slotIndex, bool enabled)
    {
        var session = ResolveOperationSession();
        var roster = session?.CurrentSnapshot?.Roster
            ?? Interop.ToOperationSnapshot(Interop.CreateNewOperation()).Roster;
        if (slotIndex >= 0 && slotIndex < roster.Length)
        {
            SetTreatSoldier(roster[slotIndex].Id, enabled);
        }
    }

    public void SetTreatSoldier(string actorId, bool enabled)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _dayPlan = Interop.SetPlanTreatSoldier(_dayPlan, actorId, enabled);
            RefreshCurrentSnapshot();
        }
    }

    public void SetRadioMode(RadioMode mode)
    {
        _dayPlan = Interop.SetPlanRadioMode(_dayPlan, mode);
        RefreshCurrentSnapshot();
    }

    public OperationSnapshotDto ExecuteDayPlan()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var planToCommit = _dayPlan;
        _dayPlan = HideoutDayPlan.Empty;
        var snapshot = session.StepHideoutDay(planToCommit);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto RelocateHideout()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        _dayPlan = HideoutDayPlan.Empty;
        var snapshot = session.RelocateHideout();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto StartNewOperation()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        _dayPlan = HideoutDayPlan.Empty;
        var snapshot = session.StartNewOperation();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(int slotIndex)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.ToggleSoldierCalibre(slotIndex);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto SelectTargetSite(RaidSiteKind site)
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.SelectTargetSite(site);
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public OperationSnapshotDto CycleTargetSite()
    {
        var session = ResolveOperationSession();
        if (session == null)
        {
            return null;
        }

        var snapshot = session.CycleTargetSite();
        ApplySnapshot(snapshot);
        return snapshot;
    }

    public void LaunchRaid()
    {
        var session = ResolveOperationSession();
        if (session == null || session.QueueRaid() == null)
        {
            return;
        }

        if (IsInsideTree())
        {
            GetTree().ChangeSceneToFile(ResolveRaidScenePathForSnapshot(session.CurrentSnapshot));
        }
    }

    private OperationSession ResolveOperationSession()
    {
        if (_operationSession != null)
        {
            return _operationSession;
        }

        if (IsInsideTree())
        {
            _operationSession = GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance;
        }
        else
        {
            _operationSession = OperationSession.Instance;
        }

        return _operationSession;
    }

    private void RefreshCurrentSnapshot()
    {
        var session = ResolveOperationSession();
        if (session != null)
        {
            ApplySnapshot(session.CurrentSnapshot);
        }
        else
        {
            ApplySnapshot(Interop.ToOperationSnapshot(Interop.CreateNewOperation()));
        }
    }

    private void OnOperationChanged()
    {
        if (_operationSession != null)
        {
            var snap = _operationSession.CurrentSnapshot;
            if (_lastObservedDay != snap.Day)
            {
                _dayPlan = HideoutDayPlan.Empty;
            }
            ApplySnapshot(snap);
        }
    }

    private void OnRestDayPressed()
    {
        RestDayColdAndDark();
    }

    private void OnCommitDayPressed()
    {
        ExecuteDayPlan();
    }

    private void OnRelocateHideoutPressed()
    {
        RelocateHideout();
    }

    private void OnLaunchRaidPressed()
    {
        LaunchRaid();
    }

    private void OnCycleTargetSitePressed()
    {
        CycleTargetSite();
    }

    private void OnNewOperationPressed()
    {
        StartNewOperation();
    }

    private void ApplySnapshot(OperationSnapshotDto snapshot)
    {
        if (snapshot != null)
        {
            _lastObservedDay = snapshot.Day;
        }

        var vm = BuildDayPlanViewModel(snapshot, _dayPlan);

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

        if (_operationVictoryBanner != null)
        {
            _operationVictoryBanner.Visible = vm.IsVictoryBannerVisible;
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
            _cycleTargetSiteButton.Disabled = !vm.CanRestOrLaunch;
        }
    }
}
