namespace StayBehind.Core

open System

/// Folds a finished raid into the campaign: roster survivors, supplies, armoury, win and alert resolution.
module OperationRaidResolution =
    let markSoldierDead (soldier: PersistentSoldier) : PersistentSoldier =
        OperationHideout.markSoldierDead soldier

    let countLostRu545Rifles (op: OperationState) (raid: SimulationState) (lost: ActorId list) : int =
        lost
        |> List.distinct
        |> List.sumBy (fun id ->
            if Map.containsKey id raid.Soldiers then
                let calibreOpt =
                    Map.tryFind id raid.StartingCalibres
                    |> Option.orElseWith (fun () -> Map.tryFind id op.Roster |> Option.map (fun ps -> ps.EquippedCalibre))
                match calibreOpt with
                | Some RifleCalibre.Ru545 -> 1
                | _ -> 0
            else
                0)

    let tryExtractUnrecoveredFieldCache (raid: SimulationState) : (Vec3 * SupplyBundle list) option =
        match raid.AbandonedFieldCache with
        | Some(pos, loot) when not (List.isEmpty loot) -> Some(pos, loot)
        | _ ->
            match raid.BaseEntrance, raid.BergenCache with
            | Some zone, CachedAt cachePos when
                zone.IsWoodland
                && zone.Radius > 0.0f
                && Vec3.distance (Vec3.flattenXZ cachePos) (Vec3.flattenXZ zone.Center) > zone.Radius
                && not (List.isEmpty raid.CachedBergenLoot) ->
                Some(cachePos, raid.CachedBergenLoot)
            | _ -> None

    let unrecoveredFieldCacheLoot (raid: SimulationState) : SupplyBundle list =
        match raid.BaseEntrance, raid.BergenCache with
        | Some zone, CachedAt cachePos when
            zone.IsWoodland
            && zone.Radius > 0.0f
            && Vec3.distance (Vec3.flattenXZ cachePos) (Vec3.flattenXZ zone.Center) > zone.Radius ->
            []
        | _ -> raid.CachedBergenLoot

    let livingSurvivorSoldiers (raid: SimulationState) (survivors: ActorId list) : SoldierState list =
        survivors
        |> List.distinct
        |> List.choose (fun id ->
            match Map.tryFind id raid.Soldiers with
            | Some s when s.Hp > 0 -> Some s
            | _ -> None)

    let recoveredBundlesForRaid
        (raid: SimulationState)
        (survivorSoldiers: SoldierState list)
        (isVictory: bool)
        : SupplyBundle list =
        if isVictory then
            let carriedAndPockets =
                survivorSoldiers
                |> List.collect (fun s -> s.CarriedBergenLoot @ Option.toList s.PocketItem)
            unrecoveredFieldCacheLoot raid @ carriedAndPockets
        else
            survivorSoldiers
            |> List.collect (fun s -> Option.toList s.PocketItem)

    let foldSuppliesAfterRaid
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (lost: ActorId list)
        (isVictory: bool)
        : SupplyStock * int =
        let unallocatedAmmo556 = max 0 (op.Supplies.Ammo556 - raid.AllocatedAmmo556 - raid.CarriedInPocketSupplies.Ammo556)
        let unallocatedAmmo545 = max 0 (op.Supplies.Ammo545 - raid.AllocatedAmmo545 - raid.CarriedInPocketSupplies.Ammo545)
        let unallocatedMeds = max 0 (op.Supplies.Meds - raid.AllocatedMeds)
        let unallocatedGrenades = max 0 (op.Grenades - raid.AllocatedGrenades)
        let baseBatteries =
            max 0 (op.Supplies.DroneBatteries - raid.AllocatedDroneBatteries - raid.CarriedInPocketSupplies.DroneBatteries)
        let baseRelayCodes = max 0 (op.Supplies.RelayCodes - raid.CarriedInPocketSupplies.RelayCodes)

        let survivorSoldiers = livingSurvivorSoldiers raid survivors

        let survivorAmmo556, survivorAmmo545 =
            survivorSoldiers
            |> List.fold
                (fun (a556, a545) s ->
                    let rounds = max 0 s.AmmoRounds
                    match s.EquippedCalibre with
                    | RifleCalibre.Nato556 -> a556 + rounds, a545
                    | RifleCalibre.Ru545 -> a556, a545 + rounds
                    | _ -> a556, a545)
                (0, 0)

        let survivorGrenades =
            survivorSoldiers |> List.sumBy (fun s -> max 0 s.Grenades)

        let recoveredBundles = recoveredBundlesForRaid raid survivorSoldiers isVictory

        let scavengedGrenades =
            recoveredBundles
            |> List.sumBy (fun b -> if b.Kind = SupplyKind.Grenades then max 0 b.Quantity else 0)

        let recoveredStock = Logistics.sumBundlesToStock recoveredBundles
        let lostRu545 = countLostRu545Rifles op raid lost
        let revivesUsed = max 0 (raid.AllocatedMeds + raid.LootedMedsIntoKits - raid.FirstAidKits)

        let finalMeds =
            if isVictory then
                let netLootMeds = max 0 (recoveredStock.Meds - raid.CarriedInPocketSupplies.Meds)
                max 0 (unallocatedMeds + raid.AllocatedMeds + netLootMeds - revivesUsed)
            else
                let excessRevives = max 0 (revivesUsed - raid.AllocatedMeds)
                max 0 (unallocatedMeds + recoveredStock.Meds - excessRevives)

        let stock =
            { Rations = op.Supplies.Rations + recoveredStock.Rations
              Fuel = op.Supplies.Fuel + recoveredStock.Fuel
              Meds = finalMeds
              DroneBatteries = baseBatteries + recoveredStock.DroneBatteries
              Ammo556 = unallocatedAmmo556 + recoveredStock.Ammo556 + survivorAmmo556
              Ammo545 = unallocatedAmmo545 + recoveredStock.Ammo545 + survivorAmmo545
              Rifles545 = max 0 (op.Supplies.Rifles545 + recoveredStock.Rifles545 - lostRu545)
              DemolitionParts = op.Supplies.DemolitionParts + recoveredStock.DemolitionParts
              RelayCodes = baseRelayCodes + recoveredStock.RelayCodes }
        stock, unallocatedGrenades + survivorGrenades + scavengedGrenades

    let foldArmouryAfterRaid
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (isVictory: bool)
        : ArmouryStock =
        let survivorSoldiers = livingSurvivorSoldiers raid survivors
        let recoveredBundles = recoveredBundlesForRaid raid survivorSoldiers isVictory
        Sabotage.foldArmouryAfterRaid op.Armoury raid.AllocatedAmmo22Lr raid.AllocatedAmmo9mm survivorSoldiers recoveredBundles

    /// The relay counts as sabotaged from the recorded flag or from the fixtures, so a fold never depends on step ordering.
    let isRelayRigged (raid: SimulationState) : bool =
        SortieResolution.isPrimarySabotageComplete raid

    /// A relay-mast PE8 still on its fuse at the fold is resolved as detonated off-map.
    /// An in-raid `DestroyedBlast` already raised its alert through the normal blast path, so it adds nothing here.
    let postBlastAlertBonus (raid: SimulationState) : int =
        let mastStillFused =
            raid.TacticalFixtures
            |> Map.exists (fun id f ->
                NodeId.value id = Sabotage.RelayMastPe8FixtureId
                && (match f.State with
                    | DelayArmed _ -> true
                    | _ -> false))
        if mastStillFused then Sabotage.PostBlastAlertBonus else 0

    let resolveRosterWithSurvivors
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (lost: ActorId list)
        (isVictory: bool)
        : OperationState =
        let isParish = op.Parish.IsSome
        let nextDay = if isParish then op.Day else op.Day + 1
        let survivorSet = Set.ofList survivors
        let lostSet = Set.ofList lost
        let nextRoster =
            op.Roster
            |> Map.map (fun id persistent ->
                if persistent.IsDead || Set.contains id lostSet then
                    markSoldierDead persistent
                elif Set.contains id survivorSet then
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp > 0 ->
                        let cap = Math.Clamp(rs.RevivedCap, 1, 100)
                        let hp = Math.Clamp(rs.Hp, 1, cap)
                        let nextRestDays =
                            if hp = 100 && cap = 100 then 0
                            elif cap < persistent.RevivedCap then 0
                            else persistent.MedicalRestDays
                        let keptPocket =
                            match rs.PocketItem with
                            | Some item when Sabotage.shouldUnpackPocketToHideout item.Kind -> None
                            | other -> other
                        { persistent with
                            Hp = hp
                            RevivedCap = cap
                            IsDead = false
                            EquippedCalibre = rs.EquippedCalibre
                            Readiness = Readiness.applyWeatherExposure raid.Weather rs.Readiness
                            PocketItem = keptPocket
                            MedicalRestDays = nextRestDays
                            Loadout = { rs.Loadout with FragGrenades = min Logistics.MaxGrenadesPerSoldier (max 0 rs.Grenades) } }
                    | _ -> markSoldierDead persistent
                else
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp <= 0 -> markSoldierDead persistent
                    | _ -> persistent)
        let allDead =
            nextRoster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
        let hasLivingSurvivor =
            survivors
            |> List.exists (fun id ->
                match Map.tryFind id nextRoster with
                | Some s -> not s.IsDead && s.Hp > 0
                | None -> false)
        let wonOperation =
            op.Parish.IsNone && isVictory && isRelayRigged raid && not allDead && hasLivingSurvivor
        let nextOutcome =
            if allDead then
                OperationOutcome.OperationDefeat
            elif wonOperation then
                OperationOutcome.OperationVictory
            elif nextDay > op.MaxDays then
                OperationOutcome.OperationDefeat
            else
                OperationOutcome.OperationActive
        let foldedSupplies, foldedGrenades = foldSuppliesAfterRaid op raid survivors lost isVictory
        let finalSupplies =
            if wonOperation then
                { foldedSupplies with
                    DemolitionParts = max 0 (foldedSupplies.DemolitionParts - 1)
                    RelayCodes = max 0 (foldedSupplies.RelayCodes - 1) }
            else
                foldedSupplies
        let foldedArmoury = foldArmouryAfterRaid op raid survivors isVictory
        { op with
            Day = if wonOperation then op.Day else nextDay
            Supplies = finalSupplies
            Armoury = foldedArmoury
            Grenades = foldedGrenades
            Weather = if isParish then op.Weather else OperationHideout.forecastWeather op.Seed nextDay
            HasRadioWeatherIntel = if isParish then op.HasRadioWeatherIntel else false
            HasRadioPatrolIntel = if isParish then op.HasRadioPatrolIntel else false
            Roster = nextRoster
            Outcome = nextOutcome }

    let computeAlertAndCompromise (op: OperationState) (raid: SimulationState) : int * int =
        let escapedCount = raid.EscapedRunnerIds |> List.distinct |> List.length
        let patrolCasualties =
            raid.Patrol
            |> Map.toSeq
            |> Seq.sumBy (fun (_, m) -> if m.Hp <= 0 then 1 else 0)
        let qrfTriggered = raid.QrfRemainingSeconds.IsSome || raid.QrfWaveState <> Dormant || raid.QrfWaveCount > 0
        let isScattered =
            match raid.Outcome with
            | ScatteredByQrf _ -> true
            | _ -> false
        let combatOrQrfOccurred = qrfTriggered || patrolCasualties > 0 || isScattered

        let baseAlertDelta, baseCompromiseDelta =
            if escapedCount > 0 then
                20 * escapedCount, 15 * escapedCount
            elif combatOrQrfOccurred then
                10 + 2 * patrolCasualties, 5
            else
                0, 0

        let scatterAlertBonus, scatterCompromiseBonus =
            if isScattered then 15, 20 else 0, 0

        let waveAlertBonus = QrfWave.BaseWaveAlertDelta * max 0 raid.QrfWaveCount

        let exposureAlertDelta, exposureCompromiseDelta =
            match raid.BaseExposure with
            | Some summary ->
                (if summary.AnySquadmateInEnemyLos then 10 else 0),
                max 0 summary.CompromiseDelta
            | None -> 0, 0

        let nextAlert =
            Math.Clamp(op.ParishAlert + baseAlertDelta + scatterAlertBonus + waveAlertBonus + exposureAlertDelta, 0, 100)
        let nextCompromise =
            Math.Clamp(op.HideoutCompromise + baseCompromiseDelta + scatterCompromiseBonus + exposureCompromiseDelta, 0, 100)
        nextAlert, nextCompromise
