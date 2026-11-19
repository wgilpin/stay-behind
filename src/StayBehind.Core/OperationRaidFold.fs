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
            StartingSoldierHp = hydratedSoldiers |> Map.map (fun _ s -> s.Hp)
            StartingDroneBattery = seededDrone |> Option.map (fun d -> d.Battery) |> Option.defaultValue 0.0f
            HasSortieActivity = false
            IsSortieScrubbed = false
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
        let siteContainers =
            match op.Parish with
            | Some parish -> parish.PersistentContainers
            | None -> containersForSite op effectiveSite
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

    let private persistParishState (op: OperationState) (raid: SimulationState) : ParishSectorState option =
        op.Parish
        |> Option.map (fun parish ->
            let mergedContainers =
                raid.LootNodes
                |> Map.fold
                    (fun acc nodeId node ->
                        if node.Kind = LootNodeKind.Container then
                            Map.add nodeId node acc
                        else
                            acc)
                    parish.PersistentContainers
            { parish with
                PersistentContainers = mergedContainers
                IsRelaySabotaged = parish.IsRelaySabotaged || OperationRaidResolution.isRelayRigged raid })

    let resolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let nextSites = persistSiteContainers op raid
            let nextParish = persistParishState op raid
            match raid.Outcome with
            | InProgress -> op
            | Defeat ->
                let nextDay = op.Day + 1
                let nextAlert, nextCompromise = OperationRaidResolution.computeAlertAndCompromise op raid
                let lostIds = raid.Soldiers |> Map.toList |> List.map fst
                let nextRoster =
                    op.Roster
                    |> Map.map (fun id persistent ->
                        if persistent.IsDead then
                            OperationRaidResolution.markSoldierDead persistent
                        else
                            match Map.tryFind id raid.Soldiers with
                            | Some _ -> OperationRaidResolution.markSoldierDead persistent
                            | None -> persistent)
                let foldedSupplies, foldedGrenades = OperationRaidResolution.foldSuppliesAfterRaid op raid [] lostIds false
                let foldedArmoury = OperationRaidResolution.foldArmouryAfterRaid op raid [] false
                { op with
                    Day = nextDay
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    WasForcedBugOut = false
                    Sites = nextSites
                    Parish = nextParish
                    Supplies = foldedSupplies
                    Armoury = foldedArmoury
                    Grenades = foldedGrenades
                    Weather = OperationHideout.forecastWeather op.Seed nextDay
                    HasRadioWeatherIntel = false
                    HasRadioPatrolIntel = false
                    Roster = nextRoster
                    Outcome = OperationOutcome.OperationDefeat }
            | Victory(extracted, lost) ->
                if raid.IsSortieScrubbed && SortieResolution.isUntouchedSortie raid && List.isEmpty lost then
                    let exposureDelta =
                        raid.BaseExposure
                        |> Option.map (fun e -> max 0 e.CompromiseDelta)
                        |> Option.defaultValue 0
                    if exposureDelta > 0 then
                        { op with HideoutCompromise = Math.Clamp(op.HideoutCompromise + exposureDelta, 0, 100) }
                        |> OperationHideout.resolveForcedBugOutIfNeeded
                    else
                        op
                else
                    let nextAlert, nextCompromise = OperationRaidResolution.computeAlertAndCompromise op raid
                    let nextDroneCharge =
                        match raid.Drone with
                        | Some d -> Math.Clamp(d.Battery, 0.0f, 1.0f)
                        | None -> Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
                    let folded = OperationRaidResolution.resolveRosterWithSurvivors op raid extracted lost true
                    let offMapAlert =
                        if folded.Outcome = OperationOutcome.OperationVictory then
                            OperationRaidResolution.postBlastAlertBonus raid
                        else
                            0
                    { folded with
                        HideoutCompromise = nextCompromise
                        ParishAlert = Math.Clamp(nextAlert + offMapAlert, 0, 100)
                        DroneCharge = nextDroneCharge
                        Sites = nextSites
                        Parish = nextParish }
                    |> OperationHideout.resolveForcedBugOutIfNeeded
            | RetreatedMapEdge(retreated, lost) ->
                let nextAlert, nextCompromise = OperationRaidResolution.computeAlertAndCompromise op raid
                { OperationRaidResolution.resolveRosterWithSurvivors op raid retreated lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites
                    Parish = nextParish }
                |> OperationHideout.resolveForcedBugOutIfNeeded
            | ScatteredByQrf(scattered, lost) ->
                let nextAlert, nextCompromise = OperationRaidResolution.computeAlertAndCompromise op raid
                { OperationRaidResolution.resolveRosterWithSurvivors op raid scattered lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites
                    Parish = nextParish }
                |> OperationHideout.resolveForcedBugOutIfNeeded
