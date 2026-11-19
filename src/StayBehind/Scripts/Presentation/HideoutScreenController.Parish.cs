using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

/// <summary>
/// Parish-specific Hideout status, sabotage summary, and terminal outcome banner formatting.
/// </summary>
public partial class HideoutScreenController
{
    public static string FormatParishGarrisonBand(int reserve)
    {
        if (reserve <= 0)
        {
            return "ELIMINATED";
        }

        if (reserve <= 9)
        {
            return "WEAK";
        }

        if (reserve <= 18)
        {
            return "REDUCED";
        }

        return "FULL STRENGTH";
    }

    public static string FormatParishClockText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "22:00";
        }

        string clockText = string.IsNullOrWhiteSpace(snapshot.ClockText)
            ? NightClock.formatClock24h(snapshot.NightMinutes)
            : snapshot.ClockText;
        return NightClock.formatClockWithLight(clockText, snapshot.DawnLightLevel);
    }

    public static string FormatParishStatusText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "22:00 | GARRISON: UNKNOWN | [COMMS: INTACT | FUEL: INTACT | HQ: INTACT]";
        }

        string clock = FormatParishClockText(snapshot);
        var status = snapshot.ParishStatus;
        int reserve = Math.Max(0, status.GarrisonReserve);
        string garrisonPart = snapshot.HasRadioPatrolIntel
            ? $"GARRISON: {reserve} TROOPS"
            : $"GARRISON: {FormatParishGarrisonBand(reserve)}";
        string commsTag = status.IsRelaySabotaged ? "CUT" : "INTACT";
        string fuelTag = status.IsFuelSabotaged ? "BURNED" : "INTACT";
        string hqTag = status.IsGarrisonHqSabotaged ? "DESTROYED" : "INTACT";
        return $"{clock} | {garrisonPart} | [COMMS: {commsTag} | FUEL: {fuelTag} | HQ: {hqTag}]";
    }

    public static bool IsParishSabotageComplete(OperationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsParishOperation)
        {
            return false;
        }

        var status = snapshot.ParishStatus;
        return status.GarrisonReserve <= 0
            || (status.IsRelaySabotaged && status.IsFuelSabotaged && status.IsGarrisonHqSabotaged);
    }

    public static string FormatParishVictoryBannerText(OperationSnapshotDto snapshot)
    {
        if (snapshot != null && snapshot.IsParishOperation)
        {
            return "SECTOR LIBERATED — GARRISON BROKEN";
        }

        return "OPERATION COMPLETE — RELAY DESTROYED";
    }

    public static string FormatParishDefeatBannerText(OperationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.IsParishOperation || !snapshot.ParishStatus.IsObDestroyed)
        {
            return "OPERATION FAILED";
        }

        return snapshot.ParishStatus.DidSquadEscapeObDestruction
            ? "SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)"
            : "OB DESTROYED — ALL HANDS LOST";
    }
}
