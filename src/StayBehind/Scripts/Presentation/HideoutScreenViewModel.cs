using StayBehind.Core;
using System;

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
    public string TargetSiteId { get; init; } = "farmstead";
    public string TargetRecipePath { get; init; } = string.Empty;
    public string TargetSiteText { get; init; } = "TARGET SITE: Farmstead";
    public string ClockText { get; init; } = "22:00";
    public string WeatherText { get; init; } = "WEATHER: CLEAR";
    public string ParishAlertText { get; init; } = "PARISH ALERT: 0%";
    public string HideoutCompromiseText { get; init; } = "HIDEOUT COMPROMISE: 0%";
    public string PatrolForecastText { get; init; } = "PATROL: 6";
    public string QrfForecastText { get; init; } = "QRF: ~120s";
    public string SitePressureText { get; init; } = "PATROL: 6 (BIVOUAC, 60 HP) | QRF: ~120s";
    public bool HasRadioWeatherIntel { get; init; } = true;
    public bool HasRadioPatrolIntel { get; init; } = true;
    public string StockpileSummaryText { get; init; } = "RATIONS: 0 | FUEL: 0 | MEDS: 2 | BATTERIES: 0\n5.56MM: 120 | 5.45MM: 0 | 5.45 RIFLES: 0/0 | GRENADES: 4";
    public string ArmourySummaryText { get; init; } = string.Empty;
    public string[] PrimaryWeaponButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] PrimaryWeaponButtonEnabled { get; init; } = Array.Empty<bool>();
    public string[] SidearmButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] SidearmButtonChecked { get; init; } = Array.Empty<bool>();
    public bool[] SidearmButtonEnabled { get; init; } = Array.Empty<bool>();
    public string[] DaggerButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] DaggerButtonChecked { get; init; } = Array.Empty<bool>();
    public bool[] DaggerButtonEnabled { get; init; } = Array.Empty<bool>();
    public string[] EntryToolButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] EntryToolButtonEnabled { get; init; } = Array.Empty<bool>();
    public string[] OrdnanceButtonTexts { get; init; } = Array.Empty<string>();
    public bool[] OrdnanceButtonEnabled { get; init; } = Array.Empty<bool>();
    public string GrenadesText { get; init; } = "GRENADES: 4";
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
    public string DefeatBannerText { get; init; } = "OPERATION FAILED";
    public bool IsVictoryBannerVisible { get; init; }
    public string VictoryBannerText { get; init; } = "OPERATION COMPLETE — RELAY DESTROYED";
    public bool CanRestOrLaunch { get; init; } = true;
    public bool IsParishOperation { get; init; }
    public bool CanCycleTargetSite { get; init; } = true;
}
