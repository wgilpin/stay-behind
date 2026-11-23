namespace StayBehind.Core

module Operation =
    let DefaultMaxDays = OperationHideout.DefaultMaxDays
    let DefaultDroneOperatorId = OperationHideout.DefaultDroneOperatorId

    let forecastWeather (seed: uint32) (day: int) : WeatherCondition =
        OperationHideout.forecastWeather seed day

    let createNewWithSeed (seed: uint32) : OperationState =
        let roster =
            Simulation.FarmsteadSoldierSlots
            |> List.map (fun slot ->
                slot.Id,
                { Id = slot.Id
                  Hp = 100
                  RevivedCap = 100
                  IsDead = false
                  EquippedCalibre = RifleCalibre.Nato556
                  Readiness = Readiness.DefaultFullReadiness
                  PocketItem = None
                  MedicalRestDays = 0
                  Loadout = Loadout.presetForSoldier slot.Id })
            |> Map.ofList

        { Day = 1
          MaxDays = DefaultMaxDays
          HideoutCompromise = 0
          ParishAlert = 0
          DroneCharge = 1.0f
          Supplies = Logistics.defaultStartingSupplyStock
          Armoury = Loadout.defaultStartingArmouryStock
          Weather = forecastWeather seed 1
          TargetSite = Farmstead
          Sites = SiteManifest.seedAllSiteIntel seed
          Roster = roster
          Seed = seed
          HasRadioWeatherIntel = true
          HasRadioPatrolIntel = true
          WasForcedBugOut = false
          Grenades = Logistics.DefaultStartingGrenades
          Outcome = OperationOutcome.OperationActive
          Parish = None }

    let createNew () : OperationState =
        createNewWithSeed DeterministicRng.DefaultSeed

    let ParishMaxDays = ParishIds.ParishMaxDays

    let createNewParishWithSeed (seed: uint32) : OperationState =
        let blueprint = ParishGenerator.generate seed
        let sabotageGraph = SabotageGraph.generate seed blueprint
        let baseOp = createNewWithSeed seed
        { baseOp with
            MaxDays = ParishMaxDays
            Parish =
                Some
                    { Blueprint = blueprint
                      GarrisonReserve = ParishIds.DefaultGarrisonReserve
                      IsRelaySabotaged = false
                      IsFuelSabotaged = false
                      IsGarrisonHqSabotaged = false
                      PersistentContainers = ParishGenerator.seedPersistentContainers seed blueprint
                      FieldStashes = Map.empty
                      FixtureStates = Map.empty
                      DiscoveredOccupationIds = Set.empty
                      IsObDestroyed = false
                      NightMinutes = 0.0f
                      KilledPatrolIdsTonight = Set.empty
                      ClearedPoiIdsTonight = Set.empty
                      SabotageGraph = sabotageGraph
                      SectorHardening = Map.empty } }

    let createNewParish () : OperationState =
        createNewParishWithSeed DeterministicRng.DefaultSeed

    let expectedPatrolCount (op: OperationState) : int =
        OperationRaidFold.expectedPatrolCount op

    let expectedQrfSeconds (op: OperationState) : int =
        OperationRaidFold.expectedQrfSeconds op

    let expectedPatrolGoal (op: OperationState) : PatrolGoalKind =
        OperationRaidFold.expectedPatrolGoal op

    let expectedPatrolHp (op: OperationState) : int =
        OperationRaidFold.expectedPatrolHp op

    let beginRaid (op: OperationState) : SimulationState =
        OperationRaidFold.beginRaid op

    let beginRaidWithMap (op: OperationState) (mapDef: RaidMapDefinition) : SimulationState =
        OperationRaidFold.beginRaidWithMap op mapDef

    let countRosterCalibreTotals (roster: Map<ActorId, PersistentSoldier>) : int * int * int =
        OperationHideout.countRosterCalibreTotals roster

    let resolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        OperationRaidFold.resolveRaid op raid

    type HideoutPlanEvaluation = StayBehind.Core.HideoutPlanEvaluation

    let evaluatePlanWithEligibility
        (fuel: int)
        (rations: int)
        (meds: int)
        (rosterEligibility: Map<ActorId, bool>)
        (plan: HideoutDayPlan)
        : HideoutPlanEvaluation =
        OperationHideout.evaluatePlanWithEligibility fuel rations meds rosterEligibility plan

    let evaluatePlanSupplies (fuel: int) (rations: int) (plan: HideoutDayPlan) : HideoutPlanEvaluation =
        OperationHideout.evaluatePlanSupplies fuel rations plan

    let isSoldierEligibleForMedicalRest (s: PersistentSoldier) : bool =
        OperationHideout.isSoldierEligibleForMedicalRest s

    let evaluateHideoutPlan (plan: HideoutDayPlan) (op: OperationState) : HideoutPlanEvaluation =
        OperationHideout.evaluateHideoutPlan plan op

    let stepHideoutDay (plan: HideoutDayPlan) (op: OperationState) : OperationState =
        OperationHideout.stepHideoutDay plan op

    let stepHideoutColdRest (op: OperationState) : OperationState =
        OperationHideout.stepHideoutColdRest op

    let relocationCarryLimit (op: OperationState) : int =
        OperationHideout.relocationCarryLimit op

    let currentBulkSupplyUnits (op: OperationState) : int =
        OperationHideout.currentBulkSupplyUnits op

    let relocateHideout (op: OperationState) : OperationState =
        OperationHideout.relocateHideout op

    let availableRifles545 (op: OperationState) : int =
        OperationHideoutLoadout.availableRifles545 op

    let toggleSoldierCalibre (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.toggleSoldierCalibre actorId op

    let availableFragGrenades (op: OperationState) : int =
        OperationHideoutLoadout.availableFragGrenades op

    let assignSoldierPrimaryWeapon (actorId: ActorId) (weapon: PrimaryWeaponKind) (op: OperationState) : OperationState =
        OperationHideoutLoadout.assignSoldierPrimaryWeapon actorId weapon op

    let cycleSoldierPrimaryWeapon (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.cycleSoldierPrimaryWeapon actorId op

    let assignSoldierSidearm (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        OperationHideoutLoadout.assignSoldierSidearm actorId equip op

    let toggleSoldierSidearm (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.toggleSoldierSidearm actorId op

    let assignSoldierDagger (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        OperationHideoutLoadout.assignSoldierDagger actorId equip op

    let toggleSoldierDagger (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.toggleSoldierDagger actorId op

    let assignSoldierEntryTool (actorId: ActorId) (tool: EntryToolKind) (op: OperationState) : OperationState =
        OperationHideoutLoadout.assignSoldierEntryTool actorId tool op

    let cycleSoldierEntryTool (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.cycleSoldierEntryTool actorId op

    let adjustSoldierOrdnance (actorId: ActorId) (kind: LoadoutOrdnanceKind) (delta: int) (op: OperationState) : OperationState =
        OperationHideoutLoadout.adjustSoldierOrdnance actorId kind delta op

    let cycleSoldierOrdnance (actorId: ActorId) (op: OperationState) : OperationState =
        OperationHideoutLoadout.cycleSoldierOrdnance actorId op

    let selectTargetSite (site: RaidSiteId) (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            { op with TargetSite = site }

    let selectTargetSiteById (siteId: string) (op: OperationState) : OperationState =
        selectTargetSite (SiteManifest.fromSiteId siteId) op

    let cycleTargetSite (op: OperationState) : OperationState =
        selectTargetSite (SiteManifest.cycleNextSite op.TargetSite) op
