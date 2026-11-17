namespace StayBehind.Core

open System

module OperationRaidFold =
    type private AlertRaidProfile =
        { PatrolSpawns: PatrolSpawnConfig list
          ExpectedPatrolCount: int
          PatrolHp: int
          PatrolDamage: int
          PatrolGoal: PatrolGoalKind
          CampfirePosition: Vec3 option
          QrfDurationSeconds: float32 }

    let private alertTierValues (parishAlert: int) (baseQrfSeconds: float32) =
        let clamped = Math.Clamp(parishAlert, 0, 100)
        if clamped >= 60 then
            2, 90, 14, PatrolGoalKind.VillageSweep, false, min baseQrfSeconds 90.0f
        elif clamped >= 40 then
            1, 75, 12, PatrolGoalKind.VillageSweep, false, min baseQrfSeconds 105.0f
        elif clamped >= 25 then
            1, 75, 12, PatrolGoalKind.Bivouac, true, min baseQrfSeconds 105.0f
        else
            0, 60, 10, PatrolGoalKind.Bivouac, true, baseQrfSeconds

    let private raidProfileForAlert (site: RaidSiteId) (parishAlert: int) : AlertRaidProfile =
        match site with
        | Farmstead ->
            let rCount, hp, dmg, goal, useCampfire, qrf = alertTierValues parishAlert 120.0f
            let baseSpawns =
                if goal = PatrolGoalKind.VillageSweep then
                    Simulation.FarmsteadVillageSweepPatrolSpawns
                else
                    Simulation.FarmsteadBivouacPatrolSpawns
            let extras =
                match rCount with
                | 2 -> [ Simulation.FarmsteadReinforcementPatrol7; Simulation.FarmsteadReinforcementPatrol8 ]
                | 1 -> [ Simulation.FarmsteadReinforcementPatrol7 ]
                | _ -> []
            let spawns = baseSpawns @ extras
            { PatrolSpawns = spawns
              ExpectedPatrolCount = spawns.Length
              PatrolHp = hp
              PatrolDamage = dmg
              PatrolGoal = goal
              CampfirePosition = if useCampfire then Some Simulation.DefaultCampfirePosition else None
              QrfDurationSeconds = qrf }
        | RoadsideRelay ->
            let rCount, hp, dmg, goal, useCampfire, qrf = alertTierValues parishAlert 120.0f
            let baseSpawns =
                if goal = PatrolGoalKind.VillageSweep then
                    Simulation.RoadsideRelayVillageSweepPatrolSpawns
                else
                    Simulation.RoadsideRelayBivouacPatrolSpawns
            let extras =
                match rCount with
                | 2 -> [ Simulation.RoadsideRelayReinforcementPatrol7; Simulation.RoadsideRelayReinforcementPatrol8 ]
                | 1 -> [ Simulation.RoadsideRelayReinforcementPatrol7 ]
                | _ -> []
            let spawns = baseSpawns @ extras
            { PatrolSpawns = spawns
              ExpectedPatrolCount = spawns.Length
              PatrolHp = hp
              PatrolDamage = dmg
              PatrolGoal = goal
              CampfirePosition = if useCampfire then Some Simulation.RoadsideRelayCampfirePosition else None
              QrfDurationSeconds = qrf }
        | CustomSite siteId ->
            let manifest = SiteManifest.getOrDefault siteId
            let rCount, hp, dmg, goal, _, qrf = alertTierValues parishAlert manifest.BaseQrfSeconds
            { PatrolSpawns = []
              ExpectedPatrolCount = manifest.DefaultBasePatrolCount + rCount
              PatrolHp = hp
              PatrolDamage = dmg
              PatrolGoal = goal
              CampfirePosition = None
              QrfDurationSeconds = qrf }

    let private raidProfileForMapAndAlert (mapDef: RaidMapDefinition) (parishAlert: int) : AlertRaidProfile =
        let manifest = SiteManifest.getOrDefault mapDef.SiteId
        let rCount, hp, dmg, goal, useCampfire, qrf = alertTierValues parishAlert manifest.BaseQrfSeconds
        let baseBivouac =
            if not (List.isEmpty mapDef.BivouacPatrolSpawns) then
                mapDef.BivouacPatrolSpawns
            else
                mapDef.SweepPatrolSpawns
        let baseSweep =
            if not (List.isEmpty mapDef.SweepPatrolSpawns) then
                mapDef.SweepPatrolSpawns
            else
                mapDef.BivouacPatrolSpawns
        let baseSpawns = if goal = PatrolGoalKind.VillageSweep then baseSweep else baseBivouac
        let extras = mapDef.ReinforcementSpawns |> List.truncate rCount
        let spawns = baseSpawns @ extras
        { PatrolSpawns = spawns
          ExpectedPatrolCount = spawns.Length
          PatrolHp = hp
          PatrolDamage = dmg
          PatrolGoal = goal
          CampfirePosition = if useCampfire then mapDef.CampfirePosition else None
          QrfDurationSeconds = qrf }

    let expectedPatrolCount (op: OperationState) : int =
        (raidProfileForAlert op.TargetSite op.ParishAlert).ExpectedPatrolCount

    let expectedQrfSeconds (op: OperationState) : int =
        int (MathF.Round((raidProfileForAlert op.TargetSite op.ParishAlert).QrfDurationSeconds))

    let expectedPatrolGoal (op: OperationState) : PatrolGoalKind =
        (raidProfileForAlert op.TargetSite op.ParishAlert).PatrolGoal

    let expectedPatrolHp (op: OperationState) : int =
        (raidProfileForAlert op.TargetSite op.ParishAlert).PatrolHp

    let private soldierSlotsForSite (site: RaidSiteId) : SoldierSpawnConfig list =
        match site with
        | RoadsideRelay -> Simulation.RoadsideRelaySoldierSlots
        | _ -> Simulation.FarmsteadSoldierSlots

    let private retreatExitForSite (site: RaidSiteId) : Vec3 =
        match site with
        | RoadsideRelay -> Simulation.RoadsideRelayRetreatExit
        | _ -> Simulation.DefaultPatrolRetreatExit

    let private containersForSite (op: OperationState) (site: RaidSiteId) : Map<NodeId, LootNode> =
        match Map.tryFind site op.Sites with
        | Some siteIntel -> siteIntel.Containers
        | None -> SiteManifest.seedContainersForSite op.Seed site

    let private buildHydratedRaidState
        (op: OperationState)
        (site: RaidSiteId)
        (siteId: string)
        (soldierSlots: SoldierSpawnConfig list)
        (profile: AlertRaidProfile)
        (retreatExit: Vec3)
        (bounds: MapBounds option)
        (baseEntrance: BaseEntranceZone option)
        (qrfEntryAnchors: Vec3 list)
        (retreatExits: Vec3 list)
        (lootNodes: Map<NodeId, LootNode>)
        (tacticalFixtures: Map<NodeId, TacticalFixture>)
        : SimulationState =
        let livingSlots =
            soldierSlots
            |> List.choose (fun slot ->
                match Map.tryFind slot.Id op.Roster with
                | Some ps when not ps.IsDead && ps.Hp > 0 -> Some(slot, ps)
                | _ -> None)

        let spawns = livingSlots |> List.map fst
        let droneOp =
            if livingSlots |> List.exists (fun (slot, _) -> slot.Id = OperationHideout.DefaultDroneOperatorId) then
                Some OperationHideout.DefaultDroneOperatorId
            else
                None

        let carriedInPocket =
            livingSlots
            |> List.choose (fun (_, ps) -> ps.PocketItem)
            |> Logistics.sumBundlesToStock

        let natoIds =
            livingSlots
            |> List.choose (fun (_, ps) -> if ps.EquippedCalibre = RifleCalibre.Nato556 then Some ps.Id else None)
        let ruIds =
            livingSlots
            |> List.choose (fun (_, ps) -> if ps.EquippedCalibre = RifleCalibre.Ru545 then Some ps.Id else None)

        let freeAmmo556 = max 0 (op.Supplies.Ammo556 - carriedInPocket.Ammo556)
        let freeAmmo545 = max 0 (op.Supplies.Ammo545 - carriedInPocket.Ammo545)

        let natoAllocs, allocated556 =
            Logistics.allocateAmmoEvenly freeAmmo556 natoIds.Length Logistics.StandardCombatLoadRounds
        let ruAllocs, allocated545 =
            Logistics.allocateAmmoEvenly freeAmmo545 ruIds.Length Logistics.StandardCombatLoadRounds

        let ammoBySoldier =
            (List.zip natoIds natoAllocs) @ (List.zip ruIds ruAllocs)
            |> Map.ofList

        let effectiveLoadout (ps: PersistentSoldier) : SoldierLoadout =
            if ps.EquippedCalibre = RifleCalibre.Ru545 then
                { ps.Loadout with PrimaryWeapon = PrimaryWeaponKind.Ru545 }
            else
                ps.Loadout

        let varmintIds =
            livingSlots
            |> List.choose (fun (_, ps) ->
                if (effectiveLoadout ps).PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr then
                    Some ps.Id
                else
                    None)
        let sidearm9mmIds =
            livingSlots
            |> List.choose (fun (_, ps) ->
                if ps.Loadout.HasSuppressed9mm then Some ps.Id else None)

        let ammo22Allocs, allocated22Lr =
            Logistics.allocateAmmoEvenly (max 0 op.Armoury.Ammo22Lr) varmintIds.Length Loadout.StandardCombatLoad22LrRounds
        let ammo9mmAllocs, allocated9mm =
            Logistics.allocateAmmoEvenly (max 0 op.Armoury.Ammo9mm) sidearm9mmIds.Length Loadout.StandardCombatLoad9mmRounds

        let ammo22BySoldier = List.zip varmintIds ammo22Allocs |> Map.ofList
        let ammo9mmBySoldier = List.zip sidearm9mmIds ammo9mmAllocs |> Map.ofList

        let grenadesBySoldier, allocatedGrenades =
            livingSlots
            |> List.fold
                (fun (accMap, remaining) (_, ps) ->
                    let requested = min Logistics.MaxGrenadesPerSoldier (max 0 ps.Loadout.FragGrenades)
                    let granted = min requested remaining
                    Map.add ps.Id granted accMap, remaining - granted)
                (Map.empty, max 0 op.Grenades)
            |> fun (accMap, remaining) -> accMap, max 0 op.Grenades - remaining

        let allocatedMeds = max 0 op.Supplies.Meds
        let freeBatteries = max 0 (op.Supplies.DroneBatteries - carriedInPocket.DroneBatteries)
        let clampedDroneCharge = Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
        let seededDroneBattery, allocatedBatteries =
            if droneOp.IsSome && clampedDroneCharge <= 0.05f && freeBatteries > 0 then
                1.0f, 1
            else
                clampedDroneCharge, 0
        let startingCalibres =
            livingSlots
            |> List.map (fun (_, ps) -> ps.Id, ps.EquippedCalibre)
            |> Map.ofList

        let raidSeed = op.Seed + uint32 (max 1 op.Day)
        let baseState =
            Simulation.createScenario
                { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
                  ArrivalRadius = Simulation.DefaultArrivalRadius
                  MaxSightRange = Simulation.DefaultMaxSightRange
                  WeaponRange = Combat.DefaultWeaponRange
                  WeaponCooldownSeconds = 1.15f
                  WeaponDamage = 35
                  Seed = raidSeed
                  StartCarryingBergens = true
                  SeedRaidLoot = false
                  FirstAidKits = allocatedMeds
                  DroneOperatorId = droneOp
                  Spawns = spawns
                  PatrolSpawns = profile.PatrolSpawns
                  PatrolRetreatExit = retreatExit
                  AllowOpenExtraction = true
                  EnablePatrolRunners = true
                  EnableQrfTimer = true
                  QrfTriggerDurationSeconds = profile.QrfDurationSeconds
                  TrackAmmo = true }

        let persistentSoldiers =
            livingSlots
            |> List.map (fun (_, ps) -> ps.Id, ps)
            |> Map.ofList

        let hydratedSoldiers =
            baseState.Soldiers
            |> Map.map (fun id soldier ->
                match Map.tryFind id persistentSoldiers with
                | Some ps ->
                    let cap = Math.Clamp(ps.RevivedCap, 1, 100)
                    let hp = Math.Clamp(ps.Hp, 1, cap)
                    let ammo = Map.tryFind id ammoBySoldier |> Option.defaultValue 0
                    let ammo22 = Map.tryFind id ammo22BySoldier |> Option.defaultValue 0
                    let ammo9 = Map.tryFind id ammo9mmBySoldier |> Option.defaultValue 0
                    let grenades = Map.tryFind id grenadesBySoldier |> Option.defaultValue 0
                    let loadout = effectiveLoadout ps
                    { soldier with
                        Hp = hp
                        RevivedCap = cap
                        EquippedCalibre = ps.EquippedCalibre
                        AmmoRounds = ammo
                        Readiness = ps.Readiness
                        Stamina = Readiness.maxStamina ps.Readiness
                        PocketItem = ps.PocketItem
                        Grenades = grenades
                        Loadout = loadout
                        ActiveWeaponSlot = ActiveWeaponSlot.Primary
                        Ammo22LrRounds = ammo22
                        Ammo9mmRounds = ammo9 }
                | None -> soldier)

        let tunedPatrol =
            Simulation.tunePatrolForGoal
                baseState.ArrivalRadius
                profile.PatrolGoal
                profile.CampfirePosition
                profile.PatrolHp
                baseState.Patrol
            |> Acoustics.assignDefaultCampaignPatrolArmour

        let seededDrone =
            baseState.Drone
            |> Option.map (fun d -> { d with Battery = seededDroneBattery })

        { baseState with
            Weather = op.Weather
            Roe = SquadRoe.WeaponsTight
            SoldierWeaponCooldownSeconds = 0.55f
            PatrolWeaponDamage = profile.PatrolDamage
            PatrolGoal = profile.PatrolGoal
            CampfirePosition = profile.CampfirePosition
            WaypointDwellSeconds = Simulation.DefaultWaypointDwellSeconds
            TrackAmmo = true
            AllocatedAmmo556 = allocated556
            AllocatedAmmo545 = allocated545
            AllocatedMeds = allocatedMeds
            AllocatedDroneBatteries = allocatedBatteries
            LootedMedsIntoKits = 0
            CarriedInPocketSupplies = carriedInPocket
            StartingCalibres = startingCalibres
            Drone = seededDrone
            Soldiers = hydratedSoldiers
            Patrol = tunedPatrol
            LootNodes = lootNodes
            TacticalFixtures = tacticalFixtures
            RaidSite = site
            SiteId = siteId
            MapBounds = bounds |> Option.defaultValue baseState.MapBounds
            BaseEntrance = baseEntrance
            QrfEntryAnchors = qrfEntryAnchors
            RetreatExits = retreatExits
            StagedDemolitionParts = max 0 op.Supplies.DemolitionParts
            StagedRelayCodes = max 0 (op.Supplies.RelayCodes - carriedInPocket.RelayCodes)
            IsRelayRigged = false
            AllocatedGrenades = allocatedGrenades
            AllocatedAmmo22Lr = allocated22Lr
            AllocatedAmmo9mm = allocated9mm
            ParishAlert = Math.Clamp(op.ParishAlert, 0, 100) }

    let beginRaid (op: OperationState) : SimulationState =
        let profile = raidProfileForAlert op.TargetSite op.ParishAlert
        let siteContainers = containersForSite op op.TargetSite
        let lootNodes =
            match op.TargetSite with
            | RoadsideRelay ->
                Map.add Logistics.CommsRelayNodeId (Logistics.createCommsRelayNode ()) siteContainers
            | _ -> siteContainers
        buildHydratedRaidState
            op
            op.TargetSite
            (SiteManifest.toSiteId op.TargetSite)
            (soldierSlotsForSite op.TargetSite)
            profile
            (retreatExitForSite op.TargetSite)
            None
            None
            []
            []
            lootNodes
            Map.empty

    let beginRaidWithMap (op: OperationState) (mapDef: RaidMapDefinition) : SimulationState =
        let effectiveSiteId =
            if String.IsNullOrWhiteSpace mapDef.SiteId then op.TargetSiteId else mapDef.SiteId
        let effectiveSite = SiteManifest.fromSiteId effectiveSiteId
        let profile = raidProfileForMapAndAlert mapDef op.ParishAlert
        let siteContainers = containersForSite op effectiveSite
        let boundContainers =
            siteContainers
            |> Map.toSeq
            |> Seq.choose (fun (nodeId, node) ->
                match Map.tryFind nodeId mapDef.LootAnchors with
                | Some anchorPos -> Some(nodeId, { node with Position = anchorPos })
                | None -> None)
            |> Map.ofSeq
        let lootNodes =
            match mapDef.CommsRelayAnchor with
            | Some relayPos ->
                let relayNode = { Logistics.createCommsRelayNode () with Position = relayPos }
                Map.add Logistics.CommsRelayNodeId relayNode boundContainers
            | None -> boundContainers
        let retreatExit =
            mapDef.RetreatExits
            |> List.tryHead
            |> Option.defaultValue Simulation.DefaultPatrolRetreatExit
        let bounds = MapBounds.create mapDef.Bounds.MinX mapDef.Bounds.MaxX mapDef.Bounds.MinZ mapDef.Bounds.MaxZ
        buildHydratedRaidState
            op
            effectiveSite
            effectiveSiteId
            mapDef.SquadSpawns
            profile
            retreatExit
            (Some bounds)
            (Some mapDef.BaseEntrance)
            mapDef.QrfEntryAnchors
            mapDef.RetreatExits
            lootNodes
            mapDef.TacticalFixtures

    let private markSoldierDead (soldier: PersistentSoldier) : PersistentSoldier =
        { soldier with
            Hp = 0
            IsDead = true
            PocketItem = None
            MedicalRestDays = 0
            Loadout = Loadout.emptyLoadout }

    let private countLostRu545Rifles (op: OperationState) (raid: SimulationState) (lost: ActorId list) : int =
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

    let private unrecoveredFieldCacheLoot (raid: SimulationState) : SupplyBundle list =
        match raid.BaseEntrance, raid.BergenCache with
        | Some zone, CachedAt cachePos when
            zone.IsWoodland
            && zone.Radius > 0.0f
            && Vec3.distance (Vec3.flattenXZ cachePos) (Vec3.flattenXZ zone.Center) > zone.Radius ->
            []
        | _ -> raid.CachedBergenLoot

    let private livingSurvivorSoldiers (raid: SimulationState) (survivors: ActorId list) : SoldierState list =
        survivors
        |> List.distinct
        |> List.choose (fun id ->
            match Map.tryFind id raid.Soldiers with
            | Some s when s.Hp > 0 -> Some s
            | _ -> None)

    let private recoveredBundlesForRaid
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

    let private foldSuppliesAfterRaid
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

    let private foldArmouryAfterRaid
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (isVictory: bool)
        : ArmouryStock =
        let survivorSoldiers = livingSurvivorSoldiers raid survivors
        let recoveredBundles = recoveredBundlesForRaid raid survivorSoldiers isVictory
        Sabotage.foldArmouryAfterRaid op.Armoury raid.AllocatedAmmo22Lr raid.AllocatedAmmo9mm survivorSoldiers recoveredBundles

    let private resolveRosterWithSurvivors
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (lost: ActorId list)
        (isVictory: bool)
        : OperationState =
        let nextDay = op.Day + 1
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
            isVictory && raid.IsRelayRigged && not allDead && hasLivingSurvivor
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
            Weather = OperationHideout.forecastWeather op.Seed nextDay
            HasRadioWeatherIntel = false
            HasRadioPatrolIntel = false
            Roster = nextRoster
            Outcome = nextOutcome }

    let private computeAlertAndCompromise (op: OperationState) (raid: SimulationState) : int * int =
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

    let private persistSiteContainers (op: OperationState) (raid: SimulationState) : Map<RaidSiteId, SiteIntelState> =
        let effectiveSite =
            if not (String.IsNullOrWhiteSpace raid.SiteId) then
                SiteManifest.fromSiteId raid.SiteId
            else
                raid.RaidSite
        let updatedContainers =
            raid.LootNodes
            |> Map.filter (fun _ node -> node.Kind = LootNodeKind.Container)
        Map.add effectiveSite { Site = effectiveSite; Containers = updatedContainers } op.Sites

    let resolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let nextSites = persistSiteContainers op raid
            match raid.Outcome with
            | InProgress -> op
            | Defeat ->
                let nextDay = op.Day + 1
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                let lostIds = raid.Soldiers |> Map.toList |> List.map fst
                let nextRoster =
                    op.Roster
                    |> Map.map (fun id persistent ->
                        if persistent.IsDead then
                            markSoldierDead persistent
                        else
                            match Map.tryFind id raid.Soldiers with
                            | Some _ -> markSoldierDead persistent
                            | None -> persistent)
                let foldedSupplies, foldedGrenades = foldSuppliesAfterRaid op raid [] lostIds false
                let foldedArmoury = foldArmouryAfterRaid op raid [] false
                { op with
                    Day = nextDay
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    WasForcedBugOut = false
                    Sites = nextSites
                    Supplies = foldedSupplies
                    Armoury = foldedArmoury
                    Grenades = foldedGrenades
                    Weather = OperationHideout.forecastWeather op.Seed nextDay
                    HasRadioWeatherIntel = false
                    HasRadioPatrolIntel = false
                    Roster = nextRoster
                    Outcome = OperationOutcome.OperationDefeat }
            | Victory(extracted, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                let nextDroneCharge =
                    match raid.Drone with
                    | Some d -> Math.Clamp(d.Battery, 0.0f, 1.0f)
                    | None -> Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
                { resolveRosterWithSurvivors op raid extracted lost true with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = nextDroneCharge
                    Sites = nextSites }
                |> OperationHideout.resolveForcedBugOutIfNeeded
            | RetreatedMapEdge(retreated, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                { resolveRosterWithSurvivors op raid retreated lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites }
                |> OperationHideout.resolveForcedBugOutIfNeeded
            | ScatteredByQrf(scattered, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                { resolveRosterWithSurvivors op raid scattered lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites }
                |> OperationHideout.resolveForcedBugOutIfNeeded
