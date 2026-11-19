using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    public const float QrfCriticalThresholdSeconds = 30.0f;
    public const float QrfFinalUrgencyThresholdSeconds = 10.0f;

    public static bool ShouldShowReturnToHideoutButton(bool isCampaignRaid, MissionOutcomeKind outcome)
    {
        return isCampaignRaid &&
               (outcome == MissionOutcomeKind.Victory ||
                outcome == MissionOutcomeKind.Retreated ||
                outcome == MissionOutcomeKind.Scattered ||
                outcome == MissionOutcomeKind.Defeat);
    }

    public static bool ShouldShowReturnToHideoutButtonForOperation(
        bool isCampaignRaid,
        bool isOperationActive,
        MissionOutcomeKind outcome)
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

    public static string FormatQrfStatusText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsQrfEnabled)
        {
            return "QRF: OFF";
        }

        if (snapshot.IsQrfWaveActive || snapshot.QrfPhase == QrfPhaseKind.WaveActive)
        {
            int waveIndex = Math.Max(1, snapshot.QrfWaveCount);
            return $"QRF: WAVE {waveIndex} [NEXT {FormatQrfCountdownClockText(snapshot)}]";
        }

        if (!snapshot.HasQrfTimer)
        {
            if (snapshot.HasSiteRadioConfirmTimer)
            {
                int confirmSec = Mathf.CeilToInt(Mathf.Max(0.0f, snapshot.SiteRadioConfirmRemainingSeconds));
                return $"QRF: RADIO CONFIRM {confirmSec}s";
            }

            return "QRF: COVERT";
        }

        return $"QRF: {FormatQrfCountdownClockText(snapshot)}";
    }

    public static bool ShouldShowQrfCountdownBanner(SimulationSnapshotDto snapshot)
    {
        return snapshot != null &&
               snapshot.IsQrfEnabled &&
               (snapshot.HasQrfTimer || snapshot.IsQrfWaveActive || snapshot.QrfPhase == QrfPhaseKind.WaveActive) &&
               snapshot.Outcome == MissionOutcomeKind.InProgress;
    }

    public static bool IsQrfCountdownCritical(float remainingSeconds)
    {
        return remainingSeconds <= QrfCriticalThresholdSeconds;
    }

    public static string FormatQrfCountdownHeaderText(SimulationSnapshotDto snapshot)
    {
        if (!ShouldShowQrfCountdownBanner(snapshot))
        {
            return "";
        }

        if (snapshot.IsQrfWaveActive || snapshot.QrfPhase == QrfPhaseKind.WaveActive)
        {
            int waveIndex = Math.Max(1, snapshot.QrfWaveCount);
            return $"QRF WAVE {waveIndex} DEPLOYED — BREAK CONTACT TO WOODS!";
        }

        return IsQrfCountdownCritical(snapshot.QrfRemainingSeconds)
            ? "QRF IMMINENT — EXTRACT NOW!"
            : "QRF INBOUND — EXTRACT NOW";
    }

    public static string FormatQrfCountdownClockText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsQrfEnabled || !snapshot.HasQrfTimer)
        {
            return "00:00";
        }

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0.0f, snapshot.QrfRemainingSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes:00}:{seconds:00}";
    }

    public static double ComputeQrfCountdownProgressPercent(float remainingSeconds, float totalDurationSeconds)
    {
        float denominator = Mathf.Max(1.0f, totalDurationSeconds);
        return Mathf.Clamp(remainingSeconds / denominator, 0.0f, 1.0f) * 100.0;
    }

    public static string FormatPatrolStatusText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "PATROL [BIVOUAC]: 0 SPOTTED | 0/0 DOWN";
        }

        int total = snapshot.Patrol.Length;
        int spotted = 0;
        int downed = 0;
        int suppressed = 0;
        int pinned = 0;
        int investigating = 0;
        int armoured = 0;
        bool anyFallingBack = false;
        bool anyRunnerFleeing = false;
        for (int i = 0; i < total; i++)
        {
            var p = snapshot.Patrol[i];
            if (p.Hp <= 0)
            {
                downed++;
            }
            else if (p.Posture != PatrolPostureKind.EscapedOffMap)
            {
                if (p.IsSpotted)
                {
                    spotted++;
                }

                if (p.IsArmoured)
                {
                    armoured++;
                }

                if (p.Posture == PatrolPostureKind.Investigating)
                {
                    investigating++;
                }

                if (p.IsPinned || p.Suppression >= Suppression.PinnedThreshold)
                {
                    pinned++;
                }
                else if (p.Suppression >= Suppression.SuppressedThreshold)
                {
                    suppressed++;
                }

                if (p.Posture == PatrolPostureKind.FallingBack)
                {
                    anyFallingBack = true;
                }
                else if (p.Posture == PatrolPostureKind.RunningOffMap)
                {
                    anyRunnerFleeing = true;
                }
            }
        }

        int undiscoveredCorpses = 0;
        float minCheckInSeconds = float.MaxValue;
        var lootNodes = snapshot.LootNodes;
        if (lootNodes != null)
        {
            for (int i = 0; i < lootNodes.Length; i++)
            {
                var node = lootNodes[i];
                if (node.Kind == LootNodeKind.Corpse && !node.IsCorpseDiscovered)
                {
                    undiscoveredCorpses++;
                    if (node.CheckInRemainingSeconds > 0.0f && node.CheckInRemainingSeconds < minCheckInSeconds)
                    {
                        minCheckInSeconds = node.CheckInRemainingSeconds;
                    }
                }
            }
        }

        int escapedCount = snapshot.EscapedRunnerIds != null ? snapshot.EscapedRunnerIds.Length : 0;
        string escapedSuffix = escapedCount > 0 ? $" [ESCAPED: {escapedCount}]" : "";
        string suppressionSuffix = pinned > 0 ? $" [{pinned} PINNED]" : (suppressed > 0 ? $" [{suppressed} SUPP]" : "");
        string investigatingSuffix = investigating > 0 ? $" [{investigating} INVESTIGATING]" : "";
        string armourSuffix = armoured > 0 ? $" [{armoured} ARMOUR]" : "";
        string checkInSuffix = undiscoveredCorpses > 0
            ? (minCheckInSeconds < float.MaxValue
                ? $" [CHK {Mathf.CeilToInt(minCheckInSeconds)}s]"
                : $" [{undiscoveredCorpses} UNDISC]")
            : "";

        string goalTag = FormatPatrolGoalTag(snapshot.PatrolGoal);
        if (snapshot.IsPatrolRouted)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [CLEARED]{escapedSuffix}";
        }

        if (anyRunnerFleeing)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [RUNNER FLEEING]{escapedSuffix}{suppressionSuffix}{armourSuffix}";
        }

        if (snapshot.PatrolFallbackState == PatrolFallbackState.FallingBack || anyFallingBack)
        {
            return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN [FALLBACK]{escapedSuffix}{suppressionSuffix}{armourSuffix}";
        }

        return $"PATROL [{goalTag}]: {spotted} SPOTTED | {downed}/{total} DOWN{escapedSuffix}{investigatingSuffix}{armourSuffix}{checkInSuffix}{suppressionSuffix}";
    }

    public static string FormatSuppressionTag(float suppression, bool isPinned)
    {
        if (isPinned || suppression >= Suppression.PinnedThreshold)
        {
            return " [PINNED]";
        }

        if (suppression >= Suppression.SuppressedThreshold)
        {
            return " [SUPP]";
        }

        return "";
    }

    public static string FormatSquadRosterRowText(SoldierSnapshotDto s, bool isSelected, string droneOperatorId)
    {
        string marker = isSelected ? ">" : " ";
        string droneTag = !string.IsNullOrEmpty(droneOperatorId) && s.Id == droneOperatorId ? " [DRONE]" : "";
        if (s.Hp <= 0)
        {
            return $"{marker} {s.Id}{droneTag} | DOWN";
        }

        string orderTag = s.OrderKind switch
        {
            OrderKind.PilotDrone => "PILOT",
            OrderKind.MoveTo => "MOVE",
            OrderKind.AttackTarget => "ATK",
            OrderKind.ReviveAlly => "REV",
            OrderKind.Extract => "EXT",
            OrderKind.RetreatMapEdge => "RET",
            OrderKind.Interact => s.IsBreaching ? "BRCH" : (s.IsRigging ? "RIG" : (s.IsSearching ? "SRCH" : "LOOT")),
            _ => "HOLD"
        };
        string flags = FormatSoldierStanceTag(s.Stance);
        if (s.IsSprinting) flags += " [SPR]";
        if (s.InCover) flags += " [COV]";
        if (s.CarryingBergen) flags += " [B]";
        flags += FormatSuppressionTag(s.Suppression, s.IsPinned);

        return $"{marker} {s.Id}{droneTag} | {FormatAmmoReadout(s)} | HP {s.Hp}/{s.RevivedCap} | {orderTag}{flags}";
    }

    public static string FormatSelectedSoldierHeaderText(SoldierSnapshotDto soldier)
    {
        string sprintTag = soldier.IsSprinting ? " [SPRINT]" : "";
        string suppressionTag = FormatSuppressionTag(soldier.Suppression, soldier.IsPinned);
        return $"SOLDIER: {soldier.Id}{sprintTag}{suppressionTag}";
    }

    public const string ParishGarrisonEliminatedPrompt = "GARRISON ELIMINATED — EXTRACT AT HATCH";

    public static bool IsParishGarrisonEliminated(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null ||
            snapshot.Outcome != MissionOutcomeKind.InProgress ||
            !ParishIds.isParishSiteId(snapshot.SiteId) ||
            snapshot.RemainingGarrisonReserve != 0)
        {
            return false;
        }

        var patrol = snapshot.Patrol;
        if (patrol != null)
        {
            for (int i = 0; i < patrol.Length; i++)
            {
                if (patrol[i].Hp > 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public static string FormatParishObjectiveText(SimulationSnapshotDto snapshot)
    {
        if (IsParishGarrisonEliminated(snapshot))
        {
            return ParishGarrisonEliminatedPrompt;
        }

        if (snapshot != null && ParishIds.isParishSiteId(snapshot.SiteId) && snapshot.Outcome == MissionOutcomeKind.InProgress)
        {
            return $"PARISH GARRISON RESERVE: {Math.Max(0, snapshot.RemainingGarrisonReserve)}";
        }

        return "";
    }

    public static string FormatRelayObjectiveText(SimulationSnapshotDto snapshot) =>
        IsParishGarrisonEliminated(snapshot)
            ? ParishGarrisonEliminatedPrompt
            : ResolveRelayObjectiveText(snapshot);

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

    public static string FormatSelectedGrenadesText(SoldierSnapshotDto soldier, bool isGrenadeTargetingMode)
    {
        int count = Math.Max(0, soldier.Grenades);
        if (count <= 0)
        {
            return "GRENADES: 0";
        }

        return isGrenadeTargetingMode
            ? $"GRENADES: {count} [CLICK: THROW <= 16m | G: CANCEL]"
            : $"GRENADES: {count} [G: AIM GRENADE]";
    }

    public static string FormatFirstAidAndGrenadesText(int kits, SoldierSnapshotDto soldier, bool isGrenadeTargetingMode)
    {
        return $"FIRST AID: {Math.Max(0, kits)} | {FormatSelectedGrenadesText(soldier, isGrenadeTargetingMode)}";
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
            SupplyKind.Grenades => "Grenades",
            SupplyKind.Ammo22Lr => ".22 LR",
            SupplyKind.Ammo9mm => "9mm",
            SupplyKind.SmokeGrenades => "SMOKE",
            SupplyKind.ThermiteCharges => "THERMITE",
            SupplyKind.DelayPe8Charges => "PE8",
            SupplyKind.ClaymoreMines => "CLAYMORE",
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

        var bundles = soldier.CarriedBergenLoot ?? Array.Empty<SupplyBundleDto>();
        return $"BERGEN LOOT ({bundles.Length}/{Logistics.BergenSlotCapacity}): {FormatSupplyBundleSummary(bundles)}";
    }

    public static string FormatSquadBergenStatusText(
        bool hasBergenCache,
        bool canExtract,
        MissionOutcomeKind outcome)
    {
        if (outcome == MissionOutcomeKind.Scattered)
        {
            return "BERGEN: FORFEITED";
        }

        return FormatBergenStatusText(hasBergenCache, canExtract);
    }

    public static string FormatSelectedBergenStatusText(
        bool hasBergenCache,
        MissionOutcomeKind outcome)
    {
        if (outcome == MissionOutcomeKind.Scattered)
        {
            return "BERGEN: FORFEITED";
        }

        return hasBergenCache ? "BERGEN: CACHED" : "BERGEN: CARRIED";
    }

    public static string FormatSquadExtractionStatusText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "BERGEN: CARRIED";
        }

        if (IsParishGarrisonEliminated(snapshot))
        {
            return ParishGarrisonEliminatedPrompt;
        }

        if (!snapshot.HasBaseEntrance)
        {
            return FormatSquadBergenStatusText(snapshot.HasBergenCache, snapshot.CanExtract, snapshot.Outcome);
        }

        if (snapshot.Outcome == MissionOutcomeKind.Scattered)
        {
            return "BERGEN: FORFEITED";
        }

        if (snapshot.CanExtract)
        {
            return snapshot.HasBergenCache
                ? "BASE: WOODLAND [EXTRACT E — BERGEN CACHED]"
                : "BASE: WOODLAND [EXTRACT E]";
        }

        return snapshot.HasBergenCache
            ? "BASE: WOODLAND [CACHED]"
            : "BASE: WOODLAND [LOCKED]";
    }

    public static string FormatVictoryExtractionSummaryText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "EXTRACTED: 0 | LOST: 0";
        }

        int extractedCount = snapshot.ExtractedSoldierIds != null ? snapshot.ExtractedSoldierIds.Length : 0;
        int lostCount = snapshot.LostSoldierIds != null ? snapshot.LostSoldierIds.Length : 0;
        string baseSummary = $"EXTRACTED: {extractedCount} | LOST: {lostCount}";
        if (snapshot.ExtractionTier == SortieExtractionTier.SortieScrubbed && snapshot.IsSortieScrubbed)
        {
            baseSummary += " | SAME DAY";
        }
        else
        {
            int haulUnits = CountExtractedHaulUnits(snapshot);
            if (haulUnits > 0)
            {
                baseSummary += $" | HAUL: {haulUnits}";
            }
        }

        if (!snapshot.HasBaseExposure)
        {
            return baseSummary;
        }

        var exposure = snapshot.BaseExposure;
        if (exposure.CompromiseDelta <= 0)
        {
            return $"{baseSummary} | EXPOSURE: CLEAN (+0%)";
        }

        string reason = exposure.AnySquadmateInEnemyLos ? "SPOTTED" : "PROXIMITY";
        return $"{baseSummary} | EXPOSURE: {reason} (+{exposure.CompromiseDelta}%, NEAREST {exposure.NearestEnemyDistance:F0}m)";
    }
}
