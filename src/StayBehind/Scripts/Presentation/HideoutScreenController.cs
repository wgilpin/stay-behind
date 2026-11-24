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
    public NodePath OperationFailedLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/OperationFailedLabel");

    [Export]
    public NodePath NewOperationButtonPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/NewOperationButton");

    [Export]
    public NodePath OperationVictoryBannerPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner");

    [Export]
    public NodePath OperationVictoryLabelPath { get; set; } = new("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner/MarginContainer/BannerStack/OperationVictoryLabel");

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
    private Label _operationFailedLabel;
    private Button _newOperationButton;
    private Control _operationVictoryBanner;
    private Label _operationVictoryLabel;
    private Button _victoryNewOperationButton;

    public HideoutDayPlan CurrentDayPlan => _dayPlan;

    public override void _Ready()
    {
        BindUiNodesAndSignals();
        InitializeCorkboardUi();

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
        session?.LaunchRaid();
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
        _latestOperationSnapshot = snapshot;
        if (snapshot != null)
        {
            _lastObservedDay = snapshot.Day;
        }

        var vm = BuildDayPlanViewModel(snapshot, _dayPlan);
        ApplyThreatAndIntelLabels(snapshot, vm);
        ApplyDayPlanToggleStates(vm);
        ApplyRosterAndActionBarStates(snapshot, vm);
        RefreshCorkboardUi(snapshot);
    }
}
