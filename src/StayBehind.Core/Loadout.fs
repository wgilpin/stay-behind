namespace StayBehind.Core

open System

type PrimaryWeaponKind =
    | Unsuppressed556 = 0
    | Suppressed556 = 1
    | Suppressed22Lr = 2
    | Ru545 = 3

type ActiveWeaponSlot =
    | Primary = 0
    | Sidearm9mm = 1
    | DaggerFs = 2

type EntryToolKind =
    | None = 0
    | BoltCutters = 1
    | PryBar = 2

type LoadoutOrdnanceKind =
    | FragGrenade = 0
    | SmokeGrenade = 1
    | DelayPe8 = 2
    | Thermite = 3
    | Claymore = 4

[<Struct>]
type ArmouryStock =
    { Suppressed556Rifles: int
      Varmint22LrRifles: int
      Ammo22Lr: int
      Suppressed9mmPistols: int
      Ammo9mm: int
      FsDaggers: int
      BoltCutters: int
      PryBars: int
      DelayPe8Charges: int
      ThermiteCharges: int
      SmokeGrenades: int
      ClaymoreMines: int }

type SoldierLoadout =
    { PrimaryWeapon: PrimaryWeaponKind
      HasSuppressed9mm: bool
      HasFsDagger: bool
      EntryTool: EntryToolKind
      FragGrenades: int
      SmokeGrenades: int
      DelayPe8Charges: int
      ThermiteCharges: int
      ClaymoreMines: int }

module Loadout =
    let StandardCombatLoad22LrRounds = 25
    let StandardCombatLoad9mmRounds = 20
    let MaxOrdnancePerSoldier = 2

    let emptyArmouryStock : ArmouryStock =
        { Suppressed556Rifles = 0
          Varmint22LrRifles = 0
          Ammo22Lr = 0
          Suppressed9mmPistols = 0
          Ammo9mm = 0
          FsDaggers = 0
          BoltCutters = 0
          PryBars = 0
          DelayPe8Charges = 0
          ThermiteCharges = 0
          SmokeGrenades = 0
          ClaymoreMines = 0 }

    let emptyLoadout : SoldierLoadout =
        { PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556
          HasSuppressed9mm = false
          HasFsDagger = false
          EntryTool = EntryToolKind.None
          FragGrenades = 0
          SmokeGrenades = 0
          DelayPe8Charges = 0
          ThermiteCharges = 0
          ClaymoreMines = 0 }

    let defaultStandaloneLoadout : SoldierLoadout =
        { emptyLoadout with FragGrenades = 1 }

    let defaultStartingArmouryStock : ArmouryStock =
        { Suppressed556Rifles = 1
          Varmint22LrRifles = 0
          Ammo22Lr = 40
          Suppressed9mmPistols = 1
          Ammo9mm = 30
          FsDaggers = 1
          BoltCutters = 0
          PryBars = 0
          DelayPe8Charges = 1
          ThermiteCharges = 1
          SmokeGrenades = 2
          ClaymoreMines = 1 }

    let presetForSoldier (actorId: ActorId) : SoldierLoadout =
        match ActorId.value actorId with
        | "soldier-1" ->
            { emptyLoadout with
                PrimaryWeapon = PrimaryWeaponKind.Suppressed556
                EntryTool = EntryToolKind.BoltCutters
                FragGrenades = 1
                SmokeGrenades = 1 }
        | "soldier-2" ->
            { emptyLoadout with
                PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
                HasSuppressed9mm = true
                HasFsDagger = true
                FragGrenades = 1
                SmokeGrenades = 1 }
        | "soldier-3" ->
            { emptyLoadout with
                PrimaryWeapon = PrimaryWeaponKind.Suppressed556
                EntryTool = EntryToolKind.PryBar
                FragGrenades = 1
                DelayPe8Charges = 1
                ThermiteCharges = 1 }
        | "soldier-4" ->
            { emptyLoadout with
                PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556
                FragGrenades = 1
                ClaymoreMines = 1 }
        | _ -> defaultStandaloneLoadout

    let covertOrdnanceCount (loadout: SoldierLoadout) : int =
        max 0 loadout.SmokeGrenades
        + max 0 loadout.DelayPe8Charges
        + max 0 loadout.ThermiteCharges
        + max 0 loadout.ClaymoreMines

    let returnPrimaryToArmoury (weapon: PrimaryWeaponKind) (armoury: ArmouryStock) : ArmouryStock =
        match weapon with
        | PrimaryWeaponKind.Suppressed556 ->
            { armoury with Suppressed556Rifles = armoury.Suppressed556Rifles + 1 }
        | PrimaryWeaponKind.Suppressed22Lr ->
            { armoury with Varmint22LrRifles = armoury.Varmint22LrRifles + 1 }
        | _ -> armoury

    let checkoutPrimaryFromArmoury (weapon: PrimaryWeaponKind) (armoury: ArmouryStock) : ArmouryStock =
        match weapon with
        | PrimaryWeaponKind.Suppressed556 ->
            { armoury with Suppressed556Rifles = max 0 (armoury.Suppressed556Rifles - 1) }
        | PrimaryWeaponKind.Suppressed22Lr ->
            { armoury with Varmint22LrRifles = max 0 (armoury.Varmint22LrRifles - 1) }
        | _ -> armoury

    let returnEntryToolToArmoury (tool: EntryToolKind) (armoury: ArmouryStock) : ArmouryStock =
        match tool with
        | EntryToolKind.BoltCutters ->
            { armoury with BoltCutters = armoury.BoltCutters + 1 }
        | EntryToolKind.PryBar ->
            { armoury with PryBars = armoury.PryBars + 1 }
        | _ -> armoury

    let checkoutEntryToolFromArmoury (tool: EntryToolKind) (armoury: ArmouryStock) : ArmouryStock =
        match tool with
        | EntryToolKind.BoltCutters ->
            { armoury with BoltCutters = max 0 (armoury.BoltCutters - 1) }
        | EntryToolKind.PryBar ->
            { armoury with PryBars = max 0 (armoury.PryBars - 1) }
        | _ -> armoury

    let ordnanceCountForKind (kind: LoadoutOrdnanceKind) (loadout: SoldierLoadout) : int =
        match kind with
        | LoadoutOrdnanceKind.FragGrenade -> max 0 loadout.FragGrenades
        | LoadoutOrdnanceKind.SmokeGrenade -> max 0 loadout.SmokeGrenades
        | LoadoutOrdnanceKind.DelayPe8 -> max 0 loadout.DelayPe8Charges
        | LoadoutOrdnanceKind.Thermite -> max 0 loadout.ThermiteCharges
        | LoadoutOrdnanceKind.Claymore -> max 0 loadout.ClaymoreMines
        | _ -> 0

    let setOrdnanceCountForKind (kind: LoadoutOrdnanceKind) (count: int) (loadout: SoldierLoadout) : SoldierLoadout =
        let safeCount = max 0 count
        match kind with
        | LoadoutOrdnanceKind.FragGrenade -> { loadout with FragGrenades = safeCount }
        | LoadoutOrdnanceKind.SmokeGrenade -> { loadout with SmokeGrenades = safeCount }
        | LoadoutOrdnanceKind.DelayPe8 -> { loadout with DelayPe8Charges = safeCount }
        | LoadoutOrdnanceKind.Thermite -> { loadout with ThermiteCharges = safeCount }
        | LoadoutOrdnanceKind.Claymore -> { loadout with ClaymoreMines = safeCount }
        | _ -> loadout

    let armouryOrdnanceCount (kind: LoadoutOrdnanceKind) (armoury: ArmouryStock) : int =
        match kind with
        | LoadoutOrdnanceKind.SmokeGrenade -> max 0 armoury.SmokeGrenades
        | LoadoutOrdnanceKind.DelayPe8 -> max 0 armoury.DelayPe8Charges
        | LoadoutOrdnanceKind.Thermite -> max 0 armoury.ThermiteCharges
        | LoadoutOrdnanceKind.Claymore -> max 0 armoury.ClaymoreMines
        | _ -> 0

    let adjustArmouryOrdnance (kind: LoadoutOrdnanceKind) (delta: int) (armoury: ArmouryStock) : ArmouryStock =
        match kind with
        | LoadoutOrdnanceKind.SmokeGrenade ->
            { armoury with SmokeGrenades = max 0 (armoury.SmokeGrenades + delta) }
        | LoadoutOrdnanceKind.DelayPe8 ->
            { armoury with DelayPe8Charges = max 0 (armoury.DelayPe8Charges + delta) }
        | LoadoutOrdnanceKind.Thermite ->
            { armoury with ThermiteCharges = max 0 (armoury.ThermiteCharges + delta) }
        | LoadoutOrdnanceKind.Claymore ->
            { armoury with ClaymoreMines = max 0 (armoury.ClaymoreMines + delta) }
        | _ -> armoury

    let returnCovertOrdnanceToArmoury (loadout: SoldierLoadout) (armoury: ArmouryStock) : ArmouryStock =
        { armoury with
            SmokeGrenades = armoury.SmokeGrenades + max 0 loadout.SmokeGrenades
            DelayPe8Charges = armoury.DelayPe8Charges + max 0 loadout.DelayPe8Charges
            ThermiteCharges = armoury.ThermiteCharges + max 0 loadout.ThermiteCharges
            ClaymoreMines = armoury.ClaymoreMines + max 0 loadout.ClaymoreMines }

    let clearCovertOrdnance (loadout: SoldierLoadout) : SoldierLoadout =
        { loadout with
            SmokeGrenades = 0
            DelayPe8Charges = 0
            ThermiteCharges = 0
            ClaymoreMines = 0 }

    let canUseWeaponSlot (loadout: SoldierLoadout) (slot: ActiveWeaponSlot) : bool =
        match slot with
        | ActiveWeaponSlot.Primary -> true
        | ActiveWeaponSlot.Sidearm9mm -> loadout.HasSuppressed9mm
        | ActiveWeaponSlot.DaggerFs -> loadout.HasFsDagger
        | _ -> false

    let tryParseUseKitWeaponSlot (itemKey: string) : ActiveWeaponSlot option =
        if String.IsNullOrWhiteSpace itemKey then
            None
        else
            let trimmed = itemKey.Trim()
            if trimmed.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase) then
                let slotStr = trimmed.Substring("weapon:".Length).Trim()
                match slotStr.ToLowerInvariant() with
                | "primary" -> Some ActiveWeaponSlot.Primary
                | "sidearm9mm"
                | "9mm" -> Some ActiveWeaponSlot.Sidearm9mm
                | "daggerfs"
                | "dagger" -> Some ActiveWeaponSlot.DaggerFs
                | _ -> None
            else
                None

    /// Kit keys that need a world target (`UseKitItemAt`). Phase 04 keys slot in here.
    let isSmokeKitKey (itemKey: string) : bool =
        not (String.IsNullOrWhiteSpace itemKey)
        && String.Equals(itemKey.Trim(), "smoke", StringComparison.OrdinalIgnoreCase)

    let private matchesKey (expected: string) (itemKey: string) : bool =
        not (String.IsNullOrWhiteSpace itemKey)
        && String.Equals(itemKey.Trim(), expected, StringComparison.OrdinalIgnoreCase)

    let isClaymoreTripwireKitKey (itemKey: string) : bool = matchesKey "claymore:tripwire" itemKey
    let isClaymoreCommandKitKey (itemKey: string) : bool = matchesKey "claymore:command" itemKey
    let isClaymoreDetonateKitKey (itemKey: string) : bool = matchesKey "claymore:detonate" itemKey

    let isPe8KitKey (itemKey: string) : bool = matchesKey "pe8" itemKey

    let isThermiteKitKey (itemKey: string) : bool = matchesKey "thermite" itemKey

    let isDormantPe8KitKey (itemKey: string) : bool = matchesKey "dormant_pe8" itemKey

    let isDormantThermiteKitKey (itemKey: string) : bool = matchesKey "dormant_thermite" itemKey

    let isDetonateDormantKitKey (itemKey: string) : bool = matchesKey "detonate_dormant" itemKey

    /// Kit keys routed as `UseKitItemAt` (need a world target).
    let isPositionedKitKey (itemKey: string) : bool =
        isSmokeKitKey itemKey
        || isClaymoreTripwireKitKey itemKey
        || isClaymoreCommandKitKey itemKey
        || isPe8KitKey itemKey
        || isThermiteKitKey itemKey
        || isDormantPe8KitKey itemKey
        || isDormantThermiteKitKey itemKey

    let tryResolveWeaponSlotSwitch (loadout: SoldierLoadout) (itemKey: string) : ActiveWeaponSlot option =
        match tryParseUseKitWeaponSlot itemKey with
        | Some slot when canUseWeaponSlot loadout slot -> Some slot
        | _ -> None
