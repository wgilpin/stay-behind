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

    let returnPrimaryToArmoury (weapon: PrimaryWeaponKind) (armoury: ArmouryStock) : ArmouryStock =
        match weapon with
        | PrimaryWeaponKind.Suppressed556 ->
            { armoury with Suppressed556Rifles = armoury.Suppressed556Rifles + 1 }
        | PrimaryWeaponKind.Suppressed22Lr ->
            { armoury with Varmint22LrRifles = armoury.Varmint22LrRifles + 1 }
        | _ -> armoury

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

    let tryResolveWeaponSlotSwitch (loadout: SoldierLoadout) (itemKey: string) : ActiveWeaponSlot option =
        match tryParseUseKitWeaponSlot itemKey with
        | Some slot when canUseWeaponSlot loadout slot -> Some slot
        | _ -> None
