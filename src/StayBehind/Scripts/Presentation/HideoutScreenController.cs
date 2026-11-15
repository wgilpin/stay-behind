using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public sealed class HideoutViewModel
{
    public string DayHeaderText { get; init; } = "DAY 1 / 7";
    public string[] RosterRows { get; init; } = Array.Empty<string>();
    public string[] RosterReadinessRows { get; init; } = Array.Empty<string>();
    public string[] CalibreButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] CalibreButtonEnabled { get; init; } = Array.Empty<bool>();
    public string[] TreatButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] TreatButtonChecked { get; init; } = Array.Empty<bool>();
    public bool[] TreatButtonEnabled { get; init; } = Array.Empty<bool>();
    public string FirstAidText { get; init; } = "FIRST AID: 2";
    public string TargetSiteText { get; init; } = "TARGET SITE: Farmstead";
    public string WeatherText { get; init; } = "WEATHER: CLEAR";
    public string ParishAlertText { get; init; } = "PARISH ALERT: 0%";
    public string HideoutCompromiseText { get; init; } = "HIDEOUT COMPROMISE: 0%";
    public string PatrolForecastText { get; init; } = "PATROL: 6";
    public string QrfForecastText { get; init; } = "QRF: ~120s";
    public string SitePressureText { get; init; } = "PATROL: 6 (BIVOUAC, 60 HP) | QRF: ~120s";
    public bool HasRadioWeatherIntel { get; init; } = true;
    public bool HasRadioPatrolIntel { get; init; } = true;
    public string StockpileSummaryText { get; init; } = "RATIONS: 0 | FUEL: 0 | MEDS: 2 | BATTERIES: 0\n5.56MM: 120 | 5.45MM: 0 | 5.45 RIFLES: 0/0";
    public string DroneChargeText { get; init; } = "DRONE CHARGE: 100%";
    public string SignaturePreviewText { get; init; } = "PLAN COST: 0 FUEL, 0 RATIONS, 0 MEDS | SIG: +0% (TOTAL 0%)";
    public bool CookHotMealChecked { get; init; }
    public bool DryKitChecked { get; init; }
    public bool ChargeDroneChecked { get; init; }
    public bool CanCookHotMeal { get; init; }
    public bool CanDryKit { get; init; }
    public bool CanChargeDrone { get; init; }
    public RadioMode SelectedRadioMode { get; init; } = RadioMode.RadioOff;
    public bool CanSelectRadio { get; init; } = true;
    public bool CanCommitDayPlan { get; init; } = true;
    public int PlannedFuelCost { get; init; }
    public int PlannedRationsCost { get; init; }
    public int PlannedMedsCost { get; init; }
    public int PlannedCompromiseDelta { get; init; }
    public string RationsText { get; init; } = "RATIONS: 0";
    public string FuelText { get; init; } = "FUEL: 0";
    public string MedsText { get; init; } = "MEDS: 2";
    public string BatteriesText { get; init; } = "BATTERIES: 0";
    public string Ammo556Text { get; init; } = "5.56MM: 120";
    public string Ammo545Text { get; init; } = "5.45MM: 0";
    public string Rifles545Text { get; init; } = "5.45 RIFLES: 0/0";
    public int DemolitionParts { get; init; }
    public int RelayCodes { get; init; }
    public bool IsDemolitionReady { get; init; }
    public string DemolitionStatusText { get; init; } = "DEMO PARTS: 0/1 | RELAY CODES: 0/1 [INCOMPLETE]";
    public int SiteRemainingContainers { get; init; }
    public int SiteTotalContainers { get; init; }
    public string SiteLootIntelText { get; init; } = "SITE LOOT: NO INTEL";
    public string RelocationCarryText { get; init; } = "CARRY: 0 / 16";
    public bool IsRelocationOverflow { get; init; }
    public bool CanRelocate { get; init; } = true;
    public bool WillTriggerBugOut { get; init; }
    public bool IsBugOutBannerVisible { get; init; }
    public string BugOutBannerText { get; init; } = "MIDNIGHT BUG-OUT — STORES LOST";
    public bool IsDefeatBannerVisible { get; init; }
    public bool IsVictoryBannerVisible { get; init; }
    public bool CanRestOrLaunch { get; init; } = true;
}

/// <summary>
/// 2D Hideout screen presenter bound to the <see cref="OperationSession"/> autoload.
/// </summary>
public partial class HideoutScreenController : Control
{
    public const string HideoutScenePath = "res://Scenes/Ui/HideoutScreen.tscn";
    public const string FarmsteadScenePath = "res://Scenes/Maps/FarmsteadSlice1.tscn";
    public const string RoadsideRelayScenePath = "res://Scenes/Maps/RoadsideRelay.tscn";

    public static string ResolveRaidScenePath(RaidSiteKind site)
    {
        return site == RaidSiteKind.RoadsideRelay
            ? RoadsideRelayScenePath
            : FarmsteadScenePath;
    }

    public static string ResolveRaidScenePathForSnapshot(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return FarmsteadScenePath;
        }

        if (snapshot.TargetSiteKind == RaidSiteKind.RoadsideRelay
            || (!string.IsNullOrEmpty(snapshot.TargetSiteName)
                && snapshot.TargetSiteName.Contains("Roadside", StringComparison.OrdinalIgnoreCase)))
        {
            return RoadsideRelayScenePath;
        }

        return FarmsteadScenePath;
    }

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

    public static string FormatDayHeaderText(int day, int maxDays)
    {
        int safeMax = Math.Max(1, maxDays);
        int clampedDay = Math.Clamp(day, 1, safeMax);
        return $"DAY {clampedDay} / {safeMax}";
    }

    public static string FormatRosterRowText(PersistentSoldierSnapshotDto soldier)
    {
        if (soldier.IsDead || soldier.Hp <= 0)
        {
            return $"{soldier.Id} | KIA";
        }

        return $"{soldier.Id} | HP {soldier.Hp}/{soldier.RevivedCap}";
    }

    public static string FormatCalibreButtonText(RifleCalibre calibre)
    {
        return calibre == RifleCalibre.Ru545 ? "5.45MM" : "5.56MM";
    }

    public static bool CanToggleSoldierCalibre(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (snapshot == null || snapshot.Outcome != OperationOutcomeKind.Active)
        {
            return false;
        }

        if (soldier.IsDead || soldier.Hp <= 0)
        {
            return false;
        }

        return soldier.EquippedCalibre == RifleCalibre.Ru545 || snapshot.AvailableRifles545 > 0;
    }

    public static string FormatStockpileSummaryText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "RATIONS: 0 | FUEL: 0 | MEDS: 0 | BATTERIES: 0\n5.56MM: 0 | 5.45MM: 0 | 5.45 RIFLES: 0/0";
        }

        return $"RATIONS: {Math.Max(0, snapshot.Rations)} | FUEL: {Math.Max(0, snapshot.Fuel)} | MEDS: {Math.Max(0, snapshot.Meds)} | BATTERIES: {Math.Max(0, snapshot.DroneBatteries)}\n"
            + $"5.56MM: {Math.Max(0, snapshot.Ammo556)} | 5.45MM: {Math.Max(0, snapshot.Ammo545)} | 5.45 RIFLES: {Math.Max(0, snapshot.AvailableRifles545)}/{Math.Max(0, snapshot.Rifles545)}";
    }

    public static string FormatDemolitionStatusText(int demolitionParts, int relayCodes)
    {
        int safeParts = Math.Max(0, demolitionParts);
        int safeCodes = Math.Max(0, relayCodes);
        string status = safeParts >= 1 && safeCodes >= 1 ? "READY FOR RELAY" : "INCOMPLETE";
        return $"DEMO PARTS: {safeParts}/1 | RELAY CODES: {safeCodes}/1 [{status}]";
    }

    public static string FormatSiteLootIntelText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null || snapshot.TargetSiteContainers == null || snapshot.TargetSiteContainers.Length == 0)
        {
            return "SITE LOOT: NO INTEL";
        }

        int total = snapshot.TargetSiteTotalContainerCount;
        int remaining = snapshot.TargetSiteRemainingContainerCount;

        var totals = new Dictionary<SupplyKind, int>();
        foreach (var node in snapshot.TargetSiteContainers)
        {
            if (node.Contents == null)
            {
                continue;
            }

            foreach (var bundle in node.Contents)
            {
                if (bundle.Quantity <= 0)
                {
                    continue;
                }

                totals[bundle.Kind] = totals.GetValueOrDefault(bundle.Kind, 0) + bundle.Quantity;
            }
        }

        if (totals.Count == 0)
        {
            return $"SITE LOOT: {remaining}/{total} CONTAINERS | DEPLETED";
        }

        var parts = new List<string>();
        AppendSupplyIntelPart(parts, totals, SupplyKind.Rations, "RATIONS");
        AppendSupplyIntelPart(parts, totals, SupplyKind.Fuel, "FUEL");
        AppendSupplyIntelPart(parts, totals, SupplyKind.Meds, "MEDS");
        AppendSupplyIntelPart(parts, totals, SupplyKind.Batteries, "BATTERIES");
        AppendSupplyIntelPart(parts, totals, SupplyKind.DemoParts, "DEMO PARTS");
        AppendSupplyIntelPart(parts, totals, SupplyKind.RelayCodes, "RELAY CODES");

        return $"SITE LOOT: {remaining}/{total} CONTAINERS | {string.Join(", ", parts)}";
    }

    private static void AppendSupplyIntelPart(
        List<string> parts,
        Dictionary<SupplyKind, int> totals,
        SupplyKind kind,
        string label)
    {
        if (totals.TryGetValue(kind, out int qty) && qty > 0)
        {
            parts.Add($"{label} x{qty}");
        }
    }

    public static string FormatFirstAidText(int firstAidKits)
    {
        return $"FIRST AID: {Math.Max(0, firstAidKits)}";
    }

    public static string FormatTargetSiteText(string siteName)
    {
        string safeName = string.IsNullOrWhiteSpace(siteName) ? "Farmstead" : siteName;
        return $"TARGET SITE: {safeName}";
    }

    public static string FormatWeatherText(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => "WEATHER: RAIN",
            WeatherCondition.Fog => "WEATHER: FOG",
            WeatherCondition.Snow => "WEATHER: SNOW",
            _ => "WEATHER: CLEAR"
        };
    }

    public static string FormatWeatherText(WeatherCondition weather, bool hasWeatherIntel)
    {
        return hasWeatherIntel ? FormatWeatherText(weather) : "WEATHER: UNCONFIRMED [USE RADIO LISTEN]";
    }

    public static string FormatParishAlertText(int parishAlert)
    {
        return $"PARISH ALERT: {Math.Clamp(parishAlert, 0, 100)}%";
    }

    public static string FormatHideoutCompromiseText(int hideoutCompromise)
    {
        return $"HIDEOUT COMPROMISE: {Math.Clamp(hideoutCompromise, 0, 100)}%";
    }

    public static string FormatPatrolForecastText(int expectedPatrolCount)
    {
        return $"PATROL: {Math.Max(0, expectedPatrolCount)}";
    }

    public static string FormatQrfForecastText(int expectedQrfSeconds)
    {
        return $"QRF: ~{Math.Max(0, expectedQrfSeconds)}s";
    }

    public static string FormatPatrolGoalLabel(PatrolGoalKind goal)
    {
        return goal switch
        {
            PatrolGoalKind.VillageSweep => "VILLAGE SWEEP",
            PatrolGoalKind.Bivouac => "BIVOUAC",
            _ => "PATROL"
        };
    }

    public static string FormatSitePressureText(int expectedPatrolCount, int expectedQrfSeconds)
    {
        return $"{FormatPatrolForecastText(expectedPatrolCount)} | {FormatQrfForecastText(expectedQrfSeconds)}";
    }

    public static string FormatSitePressureText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "PATROL: UNCONFIRMED [USE RADIO TRANSMIT]";
        }

        if (!snapshot.HasRadioPatrolIntel)
        {
            return "PATROL: UNCONFIRMED [USE RADIO TRANSMIT]";
        }

        string goalLabel = FormatPatrolGoalLabel(snapshot.ExpectedPatrolGoal);
        return $"PATROL: {Math.Max(0, snapshot.ExpectedPatrolCount)} ({goalLabel}, {Math.Max(0, snapshot.ExpectedPatrolHp)} HP) | {FormatQrfForecastText(snapshot.ExpectedQrfSeconds)}";
    }

    public static string FormatTreatButtonText(PersistentSoldierSnapshotDto soldier)
    {
        if (!soldier.IsDead && soldier.Hp > 0 && (soldier.Hp < 100 || soldier.RevivedCap < 100))
        {
            return soldier.MedicalRestDays > 0 ? $"TREAT (D{soldier.MedicalRestDays + 1})" : "TREAT";
        }

        return "TREAT";
    }

    public static string FormatDroneChargeText(float droneCharge)
    {
        int pct = (int)MathF.Round(Math.Clamp(droneCharge, 0.0f, 1.0f) * 100.0f);
        return $"DRONE CHARGE: {pct}%";
    }

    public static string FormatSoldierReadinessText(PersistentSoldierSnapshotDto soldier)
    {
        if (soldier.IsDead || soldier.Hp <= 0)
        {
            return "KIA";
        }

        int stam = (int)MathF.Round(soldier.MaxStamina);
        int acc = (int)MathF.Round(soldier.AccuracyMultiplier * 100.0f);
        return $"STAM {stam} | ACC {acc}%";
    }

    public static string FormatRelocationCarryText(int currentBulkUnits, int carryCap)
    {
        int safeCurrent = Math.Max(0, currentBulkUnits);
        int safeCap = Math.Max(0, carryCap);
        if (safeCurrent > safeCap)
        {
            return $"CARRY: {safeCurrent} / {safeCap} (OVERFLOW: +{safeCurrent - safeCap} LEFT BEHIND)";
        }

        return $"CARRY: {safeCurrent} / {safeCap}";
    }

    public static string FormatSignaturePreviewText(OperationSnapshotDto snapshot, HideoutDayPlanPreviewDto preview)
    {
        int totalCompromise = snapshot != null ? preview.ProjectedCompromise : 0;
        bool willBugOut = snapshot != null && snapshot.Outcome == OperationOutcomeKind.Active && preview.ProjectedCompromise >= 100;
        string warning = willBugOut ? " - BUG-OUT!" : string.Empty;
        return $"PLAN COST: {preview.FuelCost} FUEL, {preview.RationsCost} RATIONS, {preview.MedsCost} MEDS | SIG: +{preview.CompromiseDelta}% (TOTAL {totalCompromise}%{warning})";
    }

    public static HideoutViewModel BuildViewModel(OperationSnapshotDto snapshot)
    {
        return BuildDayPlanViewModel(snapshot, HideoutDayPlan.Empty);
    }

    public static HideoutViewModel BuildDayPlanViewModel(OperationSnapshotDto snapshot, HideoutDayPlan plan)
    {
        if (snapshot == null)
        {
            return new HideoutViewModel();
        }

        var safePlan = plan ?? HideoutDayPlan.Empty;
        var preview = Interop.PreviewHideoutDayPlanFromSnapshot(safePlan, snapshot);
        var previewTreatEnabled = preview.CanTreatSoldiers ?? Array.Empty<bool>();
        var previewTreatChecked = preview.TreatSoldiersChecked ?? Array.Empty<bool>();

        var rows = new string[snapshot.Roster.Length];
        var readinessRows = new string[snapshot.Roster.Length];
        var btnTexts = new string[snapshot.Roster.Length];
        var btnEnabled = new bool[snapshot.Roster.Length];
        var treatTexts = new string[snapshot.Roster.Length];
        var treatChecked = new bool[snapshot.Roster.Length];
        var treatEnabled = new bool[snapshot.Roster.Length];
        for (int i = 0; i < snapshot.Roster.Length; i++)
        {
            var soldier = snapshot.Roster[i];
            rows[i] = FormatRosterRowText(soldier);
            readinessRows[i] = FormatSoldierReadinessText(soldier);
            btnTexts[i] = FormatCalibreButtonText(soldier.EquippedCalibre);
            btnEnabled[i] = CanToggleSoldierCalibre(snapshot, soldier);
            treatTexts[i] = FormatTreatButtonText(soldier);
            treatChecked[i] = i < previewTreatChecked.Length && previewTreatChecked[i];
            treatEnabled[i] = i < previewTreatEnabled.Length && previewTreatEnabled[i];
        }

        bool isDefeat = snapshot.Outcome == OperationOutcomeKind.Defeat;
        bool isVictory = snapshot.Outcome == OperationOutcomeKind.Victory;
        bool isActive = snapshot.Outcome == OperationOutcomeKind.Active;
        int carryCap = Math.Max(0, snapshot.RelocationCarryCap);
        int bulkUnits = Math.Max(0, snapshot.CurrentBulkSupplyUnits);
        bool isOverflow = bulkUnits > carryCap;
        bool willBugOut = isActive && preview.ProjectedCompromise >= 100;
        bool showBugOutBanner = snapshot.WasForcedBugOut;

        return new HideoutViewModel
        {
            DayHeaderText = FormatDayHeaderText(snapshot.Day, snapshot.MaxDays),
            RosterRows = rows,
            RosterReadinessRows = readinessRows,
            CalibreButtonTexts = btnTexts,
            CalibreButtonEnabled = btnEnabled,
            TreatButtonTexts = treatTexts,
            TreatButtonChecked = treatChecked,
            TreatButtonEnabled = treatEnabled,
            FirstAidText = FormatFirstAidText(snapshot.FirstAidKits),
            TargetSiteText = FormatTargetSiteText(snapshot.TargetSiteName),
            WeatherText = FormatWeatherText(snapshot.Weather, snapshot.HasRadioWeatherIntel),
            ParishAlertText = FormatParishAlertText(snapshot.ParishAlert),
            HideoutCompromiseText = FormatHideoutCompromiseText(snapshot.HideoutCompromise),
            PatrolForecastText = FormatPatrolForecastText(snapshot.ExpectedPatrolCount),
            QrfForecastText = FormatQrfForecastText(snapshot.ExpectedQrfSeconds),
            SitePressureText = FormatSitePressureText(snapshot),
            HasRadioWeatherIntel = snapshot.HasRadioWeatherIntel,
            HasRadioPatrolIntel = snapshot.HasRadioPatrolIntel,
            StockpileSummaryText = FormatStockpileSummaryText(snapshot),
            DroneChargeText = FormatDroneChargeText(snapshot.DroneCharge),
            SignaturePreviewText = FormatSignaturePreviewText(snapshot, preview),
            CookHotMealChecked = safePlan.CookHotMeal && preview.CanCookHotMeal,
            DryKitChecked = safePlan.DryKit && preview.CanDryKit,
            ChargeDroneChecked = safePlan.ChargeDrone && preview.CanChargeDrone,
            CanCookHotMeal = preview.CanCookHotMeal,
            CanDryKit = preview.CanDryKit,
            CanChargeDrone = preview.CanChargeDrone,
            SelectedRadioMode = preview.SelectedRadioMode,
            CanSelectRadio = isActive,
            CanCommitDayPlan = isActive,
            PlannedFuelCost = preview.FuelCost,
            PlannedRationsCost = preview.RationsCost,
            PlannedMedsCost = preview.MedsCost,
            PlannedCompromiseDelta = preview.CompromiseDelta,
            RationsText = $"RATIONS: {Math.Max(0, snapshot.Rations)}",
            FuelText = $"FUEL: {Math.Max(0, snapshot.Fuel)}",
            MedsText = $"MEDS: {Math.Max(0, snapshot.Meds)}",
            BatteriesText = $"BATTERIES: {Math.Max(0, snapshot.DroneBatteries)}",
            Ammo556Text = $"5.56MM: {Math.Max(0, snapshot.Ammo556)}",
            Ammo545Text = $"5.45MM: {Math.Max(0, snapshot.Ammo545)}",
            Rifles545Text = $"5.45 RIFLES: {Math.Max(0, snapshot.AvailableRifles545)}/{Math.Max(0, snapshot.Rifles545)}",
            DemolitionParts = Math.Max(0, snapshot.DemolitionParts),
            RelayCodes = Math.Max(0, snapshot.RelayCodes),
            IsDemolitionReady = snapshot.IsDemolitionReady,
            DemolitionStatusText = FormatDemolitionStatusText(snapshot.DemolitionParts, snapshot.RelayCodes),
            SiteRemainingContainers = Math.Max(0, snapshot.TargetSiteRemainingContainerCount),
            SiteTotalContainers = Math.Max(0, snapshot.TargetSiteTotalContainerCount),
            SiteLootIntelText = FormatSiteLootIntelText(snapshot),
            RelocationCarryText = FormatRelocationCarryText(bulkUnits, carryCap),
            IsRelocationOverflow = isOverflow,
            CanRelocate = isActive,
            WillTriggerBugOut = willBugOut,
            IsBugOutBannerVisible = showBugOutBanner,
            BugOutBannerText = "MIDNIGHT BUG-OUT — STORES LOST",
            IsDefeatBannerVisible = isDefeat,
            IsVictoryBannerVisible = isVictory,
            CanRestOrLaunch = isActive
        };
    }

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

    private static Color ThreatToneColor(int value, int elevatedThreshold, int highThreshold)
    {
        if (value >= highThreshold)
        {
            return new Color(0.96f, 0.36f, 0.34f);
        }

        if (value >= elevatedThreshold)
        {
            return new Color(0.96f, 0.78f, 0.36f);
        }

        return new Color(0.88f, 0.92f, 0.85f);
    }
}
