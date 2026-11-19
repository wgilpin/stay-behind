using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class HideoutScreenController
{
    public const string HideoutScenePath = OperationSession.HideoutScenePath;

    public static string ResolveRaidScenePath(RaidSiteKind site)
    {
        return OperationSession.ResolveRaidScenePath(site);
    }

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
            return "RATIONS: 0 | FUEL: 0 | MEDS: 0 | BATTERIES: 0\n5.56MM: 0 | 5.45MM: 0 | 5.45 RIFLES: 0/0 | GRENADES: 0\n"
                + FormatArmourySummaryText(Loadout.emptyArmouryStock);
        }

        return $"RATIONS: {Math.Max(0, snapshot.Rations)} | FUEL: {Math.Max(0, snapshot.Fuel)} | MEDS: {Math.Max(0, snapshot.Meds)} | BATTERIES: {Math.Max(0, snapshot.DroneBatteries)}\n"
            + $"5.56MM: {Math.Max(0, snapshot.Ammo556)} | 5.45MM: {Math.Max(0, snapshot.Ammo545)} | 5.45 RIFLES: {Math.Max(0, snapshot.AvailableRifles545)}/{Math.Max(0, snapshot.Rifles545)} | GRENADES: {Math.Max(0, snapshot.Grenades)}\n"
            + FormatArmourySummaryText(snapshot.Armoury);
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
        AppendSupplyIntelPart(parts, totals, SupplyKind.Rations, FormatSupplyKindLabel(SupplyKind.Rations));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Fuel, FormatSupplyKindLabel(SupplyKind.Fuel));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Meds, FormatSupplyKindLabel(SupplyKind.Meds));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Batteries, FormatSupplyKindLabel(SupplyKind.Batteries));
        AppendSupplyIntelPart(parts, totals, SupplyKind.DemoParts, FormatSupplyKindLabel(SupplyKind.DemoParts));
        AppendSupplyIntelPart(parts, totals, SupplyKind.RelayCodes, FormatSupplyKindLabel(SupplyKind.RelayCodes));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Grenades, FormatSupplyKindLabel(SupplyKind.Grenades));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Ammo22Lr, FormatSupplyKindLabel(SupplyKind.Ammo22Lr));
        AppendSupplyIntelPart(parts, totals, SupplyKind.Ammo9mm, FormatSupplyKindLabel(SupplyKind.Ammo9mm));
        AppendSupplyIntelPart(parts, totals, SupplyKind.SmokeGrenades, FormatSupplyKindLabel(SupplyKind.SmokeGrenades));
        AppendSupplyIntelPart(parts, totals, SupplyKind.ThermiteCharges, FormatSupplyKindLabel(SupplyKind.ThermiteCharges));
        AppendSupplyIntelPart(parts, totals, SupplyKind.DelayPe8Charges, FormatSupplyKindLabel(SupplyKind.DelayPe8Charges));
        AppendSupplyIntelPart(parts, totals, SupplyKind.ClaymoreMines, FormatSupplyKindLabel(SupplyKind.ClaymoreMines));

        return $"SITE LOOT: {remaining}/{total} CONTAINERS | {string.Join(", ", parts)}";
    }

    public static string FormatSupplyKindLabel(SupplyKind kind)
    {
        return kind switch
        {
            SupplyKind.Rations => "RATIONS",
            SupplyKind.Fuel => "FUEL",
            SupplyKind.Meds => "MEDS",
            SupplyKind.Batteries => "BATTERIES",
            SupplyKind.Ammo556 => "5.56",
            SupplyKind.Ammo545 => "5.45",
            SupplyKind.Rifle545 => "5.45 RIFLE",
            SupplyKind.DemoParts => "DEMO PARTS",
            SupplyKind.RelayCodes => "RELAY CODES",
            SupplyKind.Grenades => "GRENADES",
            SupplyKind.Ammo22Lr => ".22 LR",
            SupplyKind.Ammo9mm => "9mm",
            SupplyKind.SmokeGrenades => "SMOKE",
            SupplyKind.ThermiteCharges => "THERMITE",
            SupplyKind.DelayPe8Charges => "PE8",
            SupplyKind.ClaymoreMines => "CLAYMORE",
            _ => kind.ToString().ToUpperInvariant()
        };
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

    public static string FormatParishTargetSiteText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "PARISH SECTOR: MULTI-POI | 22:00";
        }

        string clock = FormatParishClockText(snapshot);
        int total = Math.Max(0, snapshot.TargetSiteTotalContainerCount);
        int remaining = Math.Max(0, snapshot.TargetSiteRemainingContainerCount);
        return total > 0
            ? $"PARISH SECTOR: ACTIVE ({remaining}/{total} CACHES) | {clock}"
            : $"PARISH SECTOR: ACTIVE (MULTI-POI) | {clock}";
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
            return snapshot.IsParishOperation
                ? $"PATROL: UNCONFIRMED [USE RADIO TRANSMIT] | {FormatQrfForecastText(snapshot.ExpectedQrfSeconds)}"
                : "PATROL: UNCONFIRMED [USE RADIO TRANSMIT]";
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
        string warning = !willBugOut
            ? string.Empty
            : (snapshot.IsParishOperation ? " - OB DESTROYED — ALL KIA!" : " - BUG-OUT!");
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
        var primaryTexts = new string[snapshot.Roster.Length];
        var primaryEnabled = new bool[snapshot.Roster.Length];
        var sidearmTexts = new string[snapshot.Roster.Length];
        var sidearmChecked = new bool[snapshot.Roster.Length];
        var sidearmEnabled = new bool[snapshot.Roster.Length];
        var daggerTexts = new string[snapshot.Roster.Length];
        var daggerChecked = new bool[snapshot.Roster.Length];
        var daggerEnabled = new bool[snapshot.Roster.Length];
        var toolTexts = new string[snapshot.Roster.Length];
        var toolEnabled = new bool[snapshot.Roster.Length];
        var ordnanceTexts = new string[snapshot.Roster.Length];
        var ordnanceEnabled = new bool[snapshot.Roster.Length];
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
            primaryTexts[i] = FormatPrimaryWeaponButtonText(soldier.Loadout.PrimaryWeapon);
            primaryEnabled[i] = CanCycleSoldierPrimaryWeapon(snapshot, soldier);
            sidearmTexts[i] = FormatSidearmButtonText(soldier.Loadout.HasSuppressed9mm);
            sidearmChecked[i] = soldier.Loadout.HasSuppressed9mm;
            sidearmEnabled[i] = CanToggleSoldierSidearm(snapshot, soldier);
            daggerTexts[i] = FormatDaggerButtonText(soldier.Loadout.HasFsDagger);
            daggerChecked[i] = soldier.Loadout.HasFsDagger;
            daggerEnabled[i] = CanToggleSoldierDagger(snapshot, soldier);
            toolTexts[i] = FormatEntryToolButtonText(soldier.Loadout.EntryTool);
            toolEnabled[i] = CanCycleSoldierEntryTool(snapshot, soldier);
            ordnanceTexts[i] = FormatOrdnanceButtonText(soldier.Loadout);
            ordnanceEnabled[i] = CanCycleSoldierOrdnance(snapshot, soldier);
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
            TargetSiteId = string.IsNullOrWhiteSpace(snapshot.TargetSiteId) ? "farmstead" : snapshot.TargetSiteId,
            TargetRecipePath = snapshot.TargetRecipePath ?? string.Empty,
            TargetSiteText = snapshot.IsParishOperation
                ? FormatParishTargetSiteText(snapshot)
                : FormatTargetSiteText(snapshot.TargetSiteName),
            ClockText = FormatParishClockText(snapshot),
            IsParishOperation = snapshot.IsParishOperation,
            CanCycleTargetSite = !snapshot.IsParishOperation,
            WeatherText = FormatWeatherText(snapshot.Weather, snapshot.HasRadioWeatherIntel),
            ParishAlertText = FormatParishAlertText(snapshot.ParishAlert),
            HideoutCompromiseText = FormatHideoutCompromiseText(snapshot.HideoutCompromise),
            PatrolForecastText = FormatPatrolForecastText(snapshot.ExpectedPatrolCount),
            QrfForecastText = FormatQrfForecastText(snapshot.ExpectedQrfSeconds),
            SitePressureText = FormatSitePressureText(snapshot),
            HasRadioWeatherIntel = snapshot.HasRadioWeatherIntel,
            HasRadioPatrolIntel = snapshot.HasRadioPatrolIntel,
            StockpileSummaryText = FormatStockpileSummaryText(snapshot),
            ArmourySummaryText = FormatArmourySummaryText(snapshot.Armoury),
            PrimaryWeaponButtonTexts = primaryTexts,
            PrimaryWeaponButtonEnabled = primaryEnabled,
            SidearmButtonTexts = sidearmTexts,
            SidearmButtonChecked = sidearmChecked,
            SidearmButtonEnabled = sidearmEnabled,
            DaggerButtonTexts = daggerTexts,
            DaggerButtonChecked = daggerChecked,
            DaggerButtonEnabled = daggerEnabled,
            EntryToolButtonTexts = toolTexts,
            EntryToolButtonEnabled = toolEnabled,
            OrdnanceButtonTexts = ordnanceTexts,
            OrdnanceButtonEnabled = ordnanceEnabled,
            GrenadesText = $"GRENADES: {Math.Max(0, snapshot.Grenades)}",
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
            IsDemolitionReady = snapshot.IsParishOperation ? IsParishSabotageComplete(snapshot) : snapshot.IsDemolitionReady,
            DemolitionStatusText = snapshot.IsParishOperation
                ? FormatParishStatusText(snapshot)
                : FormatDemolitionStatusText(snapshot.DemolitionParts, snapshot.RelayCodes),
            SiteRemainingContainers = Math.Max(0, snapshot.TargetSiteRemainingContainerCount),
            SiteTotalContainers = Math.Max(0, snapshot.TargetSiteTotalContainerCount),
            SiteLootIntelText = FormatSiteLootIntelText(snapshot),
            RelocationCarryText = FormatRelocationCarryText(bulkUnits, carryCap),
            IsRelocationOverflow = isOverflow,
            CanRelocate = isActive && !snapshot.IsParishOperation,
            WillTriggerBugOut = willBugOut,
            IsBugOutBannerVisible = showBugOutBanner,
            BugOutBannerText = "MIDNIGHT BUG-OUT — STORES LOST",
            IsDefeatBannerVisible = isDefeat,
            DefeatBannerText = snapshot.IsParishOperation ? FormatParishDefeatBannerText(snapshot) : "OPERATION FAILED",
            IsVictoryBannerVisible = isVictory,
            VictoryBannerText = snapshot.IsParishOperation ? FormatParishVictoryBannerText(snapshot) : "OPERATION COMPLETE — RELAY DESTROYED",
            CanRestOrLaunch = isActive
        };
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
