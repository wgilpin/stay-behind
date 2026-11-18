namespace StayBehind.Core

open System

module Sabotage =
    let DefaultBreachDurationSeconds = 2.0f
    let DefaultBreachInteractRadius = Logistics.DefaultInteractRadius
    let Pe8DelaySeconds = 60.0f
    let PlantRangeMeters = 3.0f
    /// Fixture id of the relay mast; arming or blasting it marks the relay sabotaged.
    let RelayMastPe8FixtureId = "relay-mast-pe8"
    /// Fixture id of the interior relay rack; burning it marks the relay sabotaged.
    let RelayRackThermiteFixtureId = "relay-rack-thermite"
    let ThermiteBurnSeconds = 8.0f
    /// Parish Alert added when an armed relay-mast PE8 is resolved as detonated off-map at the fold.
    let PostBlastAlertBonus = 15
    /// Multiplier on the QRF countdown once a generator or patrol vehicle is destroyed.
    let QrfDegradeFactor = 1.5f

    /// Generators and patrol vehicles are recognised by id substring (`TacticalFixtureKind` stays 4 values).
    let isQrfInfrastructureId (id: string) : bool =
        not (String.IsNullOrWhiteSpace id)
        && (id.Contains("generator", StringComparison.OrdinalIgnoreCase)
            || id.Contains("vehicle", StringComparison.OrdinalIgnoreCase))

    let defaultFixtureLabel (kind: TacticalFixtureKind) : string =
        match kind with
        | TacticalFixtureKind.WireFenceBreach -> "Wire Fence"
        | TacticalFixtureKind.LockedDoorBreach -> "Locked Door"
        | TacticalFixtureKind.ExteriorPe8Target -> "Exterior Target"
        | TacticalFixtureKind.InteriorThermiteTarget -> "Interior Target"
        | _ -> "Tactical Fixture"

    let initialStateForKind (kind: TacticalFixtureKind) : TacticalFixtureState =
        match kind with
        | TacticalFixtureKind.WireFenceBreach
        | TacticalFixtureKind.LockedDoorBreach -> TacticalFixtureState.Locked
        | _ -> TacticalFixtureState.Intact

    let createInitialFixture (id: NodeId) (kind: TacticalFixtureKind) (position: Vec3) (label: string) : TacticalFixture =
        { Id = id
          Kind = kind
          Position = position
          Label = if String.IsNullOrWhiteSpace label then defaultFixtureLabel kind else label
          State = initialStateForKind kind }

    let requiredEntryTool (kind: TacticalFixtureKind) : EntryToolKind =
        match kind with
        | TacticalFixtureKind.WireFenceBreach -> EntryToolKind.BoltCutters
        | TacticalFixtureKind.LockedDoorBreach -> EntryToolKind.PryBar
        | _ -> EntryToolKind.None

    let isBreachFixtureKind (kind: TacticalFixtureKind) : bool =
        match kind with
        | TacticalFixtureKind.WireFenceBreach
        | TacticalFixtureKind.LockedDoorBreach -> true
        | _ -> false

    let canBreachFixture (soldier: SoldierState) (fixture: TacticalFixture) : bool =
        if soldier.Hp <= 0 || Suppression.isPinned soldier.Suppression then
            false
        else
            match fixture.State with
            | TacticalFixtureState.Locked when isBreachFixtureKind fixture.Kind ->
                let required = requiredEntryTool fixture.Kind
                required <> EntryToolKind.None && soldier.Loadout.EntryTool = required
            | _ -> false

    let isCovertSupplyKind (kind: SupplyKind) : bool =
        Logistics.isCovertSupplyKind kind

    let shouldUnpackPocketToHideout (kind: SupplyKind) : bool =
        kind = SupplyKind.Grenades || isCovertSupplyKind kind

    let addBundleToArmoury (armoury: ArmouryStock) (bundle: SupplyBundle) : ArmouryStock =
        if bundle.Quantity <= 0 then
            armoury
        else
            let qty = bundle.Quantity
            match bundle.Kind with
            | SupplyKind.Ammo22Lr -> { armoury with Ammo22Lr = armoury.Ammo22Lr + qty }
            | SupplyKind.Ammo9mm -> { armoury with Ammo9mm = armoury.Ammo9mm + qty }
            | SupplyKind.SmokeGrenades -> { armoury with SmokeGrenades = armoury.SmokeGrenades + qty }
            | SupplyKind.ThermiteCharges -> { armoury with ThermiteCharges = armoury.ThermiteCharges + qty }
            | SupplyKind.DelayPe8Charges -> { armoury with DelayPe8Charges = armoury.DelayPe8Charges + qty }
            | SupplyKind.ClaymoreMines -> { armoury with ClaymoreMines = armoury.ClaymoreMines + qty }
            | _ -> armoury

    let addBundlesToArmoury (armoury: ArmouryStock) (bundles: SupplyBundle list) : ArmouryStock =
        bundles |> List.fold addBundleToArmoury armoury

    let foldArmouryAfterRaid
        (initialArmoury: ArmouryStock)
        (allocated22Lr: int)
        (allocated9mm: int)
        (survivorSoldiers: SoldierState list)
        (recoveredBundles: SupplyBundle list)
        : ArmouryStock =
        let unallocated22Lr = max 0 (initialArmoury.Ammo22Lr - allocated22Lr)
        let unallocated9mm = max 0 (initialArmoury.Ammo9mm - allocated9mm)
        let survivor22Lr = survivorSoldiers |> List.sumBy (fun s -> max 0 s.Ammo22LrRounds)
        let survivor9mm = survivorSoldiers |> List.sumBy (fun s -> max 0 s.Ammo9mmRounds)
        let baseFolded =
            { initialArmoury with
                Ammo22Lr = unallocated22Lr + survivor22Lr
                Ammo9mm = unallocated9mm + survivor9mm }
        addBundlesToArmoury baseFolded recoveredBundles
