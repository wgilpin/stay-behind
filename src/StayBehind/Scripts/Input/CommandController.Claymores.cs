using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public const string ClaymoreTripwireKitKey = "claymore:tripwire";
    public const string ClaymoreCommandKitKey = "claymore:command";
    public const string ClaymoreDetonateKitKey = "claymore:detonate";

    public bool IsClaymoreTargetingMode =>
        _isGrenadeTargetingMode && IsClaymoreTargetKind(_ordnanceTargetKind);

    public static bool IsClaymoreTargetKind(OrdnanceTargetKind kind) =>
        kind == OrdnanceTargetKind.ClaymoreTripwire || kind == OrdnanceTargetKind.ClaymoreCommand;

    /// <summary>
    /// Whether a cancel input ends ordnance targeting. Esc cancels any targeting; right-click cancels
    /// only Smoke/Claymore targeting (Frag right-click keeps its existing throw behaviour).
    /// </summary>
    public static bool ShouldCancelOrdnanceTargetingOnInput(bool isTargetingMode, OrdnanceTargetKind kind, bool isEscape) =>
        isTargetingMode && (isEscape || kind == OrdnanceTargetKind.Smoke || IsClaymoreTargetKind(kind) || IsSabotageTargetKind(kind));

    public static string ResolveOrdnanceKitKey(OrdnanceTargetKind kind) => kind switch
    {
        OrdnanceTargetKind.ClaymoreTripwire => ClaymoreTripwireKitKey,
        OrdnanceTargetKind.ClaymoreCommand => ClaymoreCommandKitKey,
        OrdnanceTargetKind.Pe8 or OrdnanceTargetKind.Thermite => ResolveSabotageKitKey(kind),
        _ => "smoke",
    };

    public static int ResolveOrdnanceCarriedCount(OrdnanceTargetKind kind, SoldierSnapshotDto soldier) => kind switch
    {
        OrdnanceTargetKind.Frag => soldier.Grenades,
        OrdnanceTargetKind.Smoke => soldier.SmokeGrenades,
        OrdnanceTargetKind.Pe8 or OrdnanceTargetKind.Thermite => ResolveSabotageCarriedCount(kind, soldier),
        _ => soldier.ClaymoreMines,
    };

    public static bool HasArmedCommandClaymore(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot?.EmplacedClaymores == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.EmplacedClaymores.Length; i++)
        {
            var mine = snapshot.EmplacedClaymores[i];
            if (mine.OwnerId == actorId && mine.IsArmed && mine.Mode == ClaymoreTriggerMode.Command)
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryResolveClaymoreClackerCommand(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        out PlayerCommandDto command)
    {
        command = default;
        if (!HasAvailableOrdnanceSoldier(snapshot, selectedSoldierId) ||
            !HasArmedCommandClaymore(snapshot, selectedSoldierId))
        {
            return false;
        }

        command = PlayerCommandDto.UseKitItem(selectedSoldierId, ClaymoreDetonateKitKey);
        return true;
    }

    private static bool HasAvailableOrdnanceSoldier(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot?.Soldiers == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp > 0;
            }
        }

        return false;
    }

    public bool HandleUseKitClaymoreTripwire() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.ClaymoreTripwire);

    public bool HandleUseKitClaymoreCommand() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.ClaymoreCommand);

    public bool HandleUseKitClacker()
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!TryResolveClaymoreClackerCommand(_simulationHost.CurrentSnapshot, _selectedSoldierId, out var command))
        {
            return false;
        }

        if (_isGrenadeTargetingMode)
        {
            SetGrenadeTargetingMode(false);
        }

        _simulationHost.EnqueueCommand(command);
        return true;
    }
}
