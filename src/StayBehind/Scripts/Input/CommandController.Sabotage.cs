using StayBehind.Core;

namespace StayBehind.PlayerInput;

/// <summary>
/// Phase 04 sabotage targeting: PE8 and thermite ride the shared 3 m ordnance targeting mode and
/// dispatch <c>UseKitItemAt</c> with the key <c>pe8</c> or <c>thermite</c>.
/// </summary>
public partial class CommandController
{
    public const string Pe8KitKey = "pe8";
    public const string ThermiteKitKey = "thermite";

    public bool IsSabotageTargetingMode =>
        _isGrenadeTargetingMode && IsSabotageTargetKind(_ordnanceTargetKind);

    public static bool IsSabotageTargetKind(OrdnanceTargetKind kind) =>
        kind == OrdnanceTargetKind.Pe8 || kind == OrdnanceTargetKind.Thermite;

    public static string ResolveSabotageKitKey(OrdnanceTargetKind kind) =>
        kind == OrdnanceTargetKind.Thermite ? ThermiteKitKey : Pe8KitKey;

    public static int ResolveSabotageCarriedCount(OrdnanceTargetKind kind, SoldierSnapshotDto soldier) =>
        kind == OrdnanceTargetKind.Thermite ? soldier.ThermiteCharges : soldier.DelayPe8Charges;

    public bool HandleUseKitPe8() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.Pe8);

    public bool HandleUseKitThermite() => HandleToggleOrdnanceTargeting(OrdnanceTargetKind.Thermite);
}
