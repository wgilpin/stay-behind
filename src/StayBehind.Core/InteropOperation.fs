namespace StayBehind.Core

open System
open System.Collections.Generic
open System.Runtime.InteropServices

module internal InteropOperation =
    open InteropSnapshotMapping

    let CreateNewOperation () : OperationState =
        Operation.createNew ()

    let CreateNewParishOperation () : OperationState =
        Operation.createNewParish ()

    let CreateNewParishOperationWithSeed (seed: uint32) : OperationState =
        Operation.createNewParishWithSeed seed

    let TryGetParishBlueprint (op: OperationState, [<Out>] blueprint: byref<ParishBlueprintDto>) : bool =
        match op.Parish with
        | Some parish ->
            blueprint <- InteropParishMapping.toParishBlueprintDto parish.Blueprint
            true
        | None ->
            blueprint <- Unchecked.defaultof<ParishBlueprintDto>
            false

    let TryGetParishState (op: OperationState, [<Out>] parishState: byref<ParishStateDto>) : bool =
        match op.Parish with
        | Some parish ->
            parishState <- InteropParishMapping.toParishStateDto parish
            true
        | None ->
            parishState <- Unchecked.defaultof<ParishStateDto>
            false

    let GetSabotageGraphSnapshot (op: OperationState) : SabotageGraphSnapshotDto =
        InteropSabotageGraphMapping.toSabotageGraphSnapshotDto op

    let SetVhfLureArmed (op: OperationState) (armed: bool) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            match op.Parish with
            | None -> op
            | Some parish ->
                let nextGraph = SabotageGraph.setVhfLureArmed armed parish.SabotageGraph
                if nextGraph = parish.SabotageGraph then
                    op
                else
                    { op with Parish = Some { parish with SabotageGraph = nextGraph } }

    let BeginRaid (op: OperationState) : SimulationState =
        Operation.beginRaid op

    let BeginRaidWithMap (op: OperationState) (definition: RaidMapDefinitionDto) : SimulationState =
        definition
        |> InteropSimulationConfigs.toRaidMapDefinition
        |> Operation.beginRaidWithMap op

    let ResolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        Operation.resolveRaid op raid

    let StepHideoutColdRest (op: OperationState) : OperationState =
        Operation.stepHideoutColdRest op

    let CreateHideoutDayPlan (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        { HideoutDayPlan.Empty with
            CookHotMeal = cookHotMeal
            DryKit = dryKit
            ChargeDrone = chargeDrone }

    let private normalizeRadioMode (mode: RadioMode) : RadioMode =
        if Enum.IsDefined(typeof<RadioMode>, mode) then mode else RadioMode.RadioOff

    let CreateHideoutDayPlanWithMedicalAndRadio
        (cookHotMeal: bool)
        (dryKit: bool)
        (chargeDrone: bool)
        (treatSoldierIds: IReadOnlyList<string>)
        (radioMode: RadioMode)
        : HideoutDayPlan =
        let treatList =
            if isNull treatSoldierIds then
                []
            else
                [ for i in 0 .. treatSoldierIds.Count - 1 do
                      let raw = treatSoldierIds.[i]
                      if not (String.IsNullOrWhiteSpace raw) then
                          yield ActorId raw ]
                |> List.distinct
        { CookHotMeal = cookHotMeal
          DryKit = dryKit
          ChargeDrone = chargeDrone
          TreatSoldierIds = treatList
          RadioMode = normalizeRadioMode radioMode }

    let SetPlanStoveTasks (plan: HideoutDayPlan) (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        { plan with
            CookHotMeal = cookHotMeal
            DryKit = dryKit
            ChargeDrone = chargeDrone }

    let SetPlanTreatSoldier (plan: HideoutDayPlan) (actorId: string) (enabled: bool) : HideoutDayPlan =
        if String.IsNullOrWhiteSpace actorId then
            plan
        else
            let target = ActorId actorId
            let nextTreatIds =
                if enabled then
                    if List.contains target plan.TreatSoldierIds then
                        plan.TreatSoldierIds
                    else
                        plan.TreatSoldierIds @ [ target ]
                else
                    plan.TreatSoldierIds |> List.filter (fun id -> id <> target)
            { plan with TreatSoldierIds = nextTreatIds }

    let SetPlanRadioMode (plan: HideoutDayPlan) (radioMode: RadioMode) : HideoutDayPlan =
        { plan with RadioMode = normalizeRadioMode radioMode }

    let StepHideoutDay (plan: HideoutDayPlan) (op: OperationState) : OperationState =
        Operation.stepHideoutDay plan op

    let RelocateHideout (op: OperationState) : OperationState =
        Operation.relocateHideout op

    let private previewPlanValues
        (fuel: int)
        (rations: int)
        (meds: int)
        (compromise: int)
        (isActive: bool)
        (rosterEligibility: (ActorId * bool) list)
        (plan: HideoutDayPlan)
        : HideoutDayPlanPreviewDto =
        let normalizedMode = normalizeRadioMode plan.RadioMode
        if not isActive then
            let n = rosterEligibility.Length
            { FuelCost = 0
              RationsCost = 0
              MedsCost = 0
              CompromiseDelta = 0
              ProjectedCompromise = Math.Clamp(compromise, 0, 100)
              CanCookHotMeal = false
              CanDryKit = false
              CanChargeDrone = false
              CanTreatSoldiers = Array.create n false
              TreatSoldiersChecked = Array.create n false
              SelectedRadioMode = normalizedMode }
        else
            let safeFuel = max 0 fuel
            let safeRations = max 0 rations
            let safeMeds = max 0 meds
            let eligibilityMap = Map.ofList rosterEligibility
            let eval = Operation.evaluatePlanWithEligibility safeFuel safeRations safeMeds eligibilityMap { plan with RadioMode = normalizedMode }
            let remainingFuel = max 0 (safeFuel - eval.FuelCost)
            let remainingMeds = max 0 (safeMeds - eval.MedsCost)
            let treatedSet = Set.ofList eval.ExecutedTreatSoldierIds
            let canTreat =
                rosterEligibility
                |> List.map (fun (id, eligible) ->
                    eligible && (Set.contains id treatedSet || remainingMeds >= 1))
                |> List.toArray
            let treatChecked =
                rosterEligibility
                |> List.map (fun (id, _) -> Set.contains id treatedSet)
                |> List.toArray
            { FuelCost = eval.FuelCost
              RationsCost = eval.RationsCost
              MedsCost = eval.MedsCost
              CompromiseDelta = eval.CompromiseDelta
              ProjectedCompromise = Math.Clamp(compromise + eval.CompromiseDelta, 0, 100)
              CanCookHotMeal = safeRations >= 1 && (eval.ExecutedCookHotMeal || remainingFuel >= 1)
              CanDryKit = eval.ExecutedDryKit || remainingFuel >= 1
              CanChargeDrone = eval.ExecutedChargeDrone || remainingFuel >= 1
              CanTreatSoldiers = canTreat
              TreatSoldiersChecked = treatChecked
              SelectedRadioMode = normalizedMode }

    let PreviewHideoutDayPlan (plan: HideoutDayPlan) (op: OperationState) : HideoutDayPlanPreviewDto =
        let rosterEligibility =
            Simulation.FarmsteadSoldierSlots
            |> List.choose (fun slot ->
                Map.tryFind slot.Id op.Roster
                |> Option.map (fun s -> s.Id, Operation.isSoldierEligibleForMedicalRest s))
        previewPlanValues
            op.Supplies.Fuel
            op.Supplies.Rations
            op.Supplies.Meds
            op.HideoutCompromise
            (op.Outcome = OperationOutcome.OperationActive)
            rosterEligibility
            plan

    let PreviewHideoutDayPlanFromSnapshot
        (plan: HideoutDayPlan)
        (snapshot: OperationSnapshotDto)
        : HideoutDayPlanPreviewDto =
        if isNull (box snapshot) then
            previewPlanValues 0 0 0 0 false [] plan
        else
            let rosterEligibility =
                snapshot.Roster
                |> Array.map (fun s ->
                    let eligible = not s.IsDead && s.Hp > 0 && (s.Hp < 100 || s.RevivedCap < 100)
                    ActorId s.Id, eligible)
                |> Array.toList
            previewPlanValues
                snapshot.Fuel
                snapshot.Rations
                snapshot.Meds
                snapshot.HideoutCompromise
                (snapshot.Outcome = OperationOutcomeKind.Active)
                rosterEligibility
                plan

    let ToggleSoldierCalibre (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then
            op
        else
            Operation.toggleSoldierCalibre (ActorId actorId) op

    let AvailableFragGrenades (op: OperationState) : int =
        Operation.availableFragGrenades op

    let AssignSoldierPrimaryWeapon (actorId: string) (weapon: PrimaryWeaponKind) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.assignSoldierPrimaryWeapon (ActorId actorId) weapon op

    let CycleSoldierPrimaryWeapon (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.cycleSoldierPrimaryWeapon (ActorId actorId) op

    let AssignSoldierSidearm (actorId: string) (equip: bool) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.assignSoldierSidearm (ActorId actorId) equip op

    let ToggleSoldierSidearm (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.toggleSoldierSidearm (ActorId actorId) op

    let AssignSoldierDagger (actorId: string) (equip: bool) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.assignSoldierDagger (ActorId actorId) equip op

    let ToggleSoldierDagger (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.toggleSoldierDagger (ActorId actorId) op

    let AssignSoldierEntryTool (actorId: string) (tool: EntryToolKind) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.assignSoldierEntryTool (ActorId actorId) tool op

    let CycleSoldierEntryTool (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.cycleSoldierEntryTool (ActorId actorId) op

    let AdjustSoldierOrdnance (actorId: string) (kind: LoadoutOrdnanceKind) (delta: int) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.adjustSoldierOrdnance (ActorId actorId) kind delta op

    let CycleSoldierOrdnance (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then op else Operation.cycleSoldierOrdnance (ActorId actorId) op

    let TargetSiteKind (op: OperationState) : RaidSiteKind =
        SiteManifest.toRaidSiteKind op.TargetSite

    let TargetSiteId (op: OperationState) : string =
        op.TargetSiteId

    let SelectTargetSite (op: OperationState, site: RaidSiteKind) : OperationState =
        Operation.selectTargetSite (SiteManifest.fromRaidSiteKind site) op

    let SelectTargetSiteById (op: OperationState, siteId: string) : OperationState =
        Operation.selectTargetSiteById siteId op

    let CycleTargetSite (op: OperationState) : OperationState =
        Operation.cycleTargetSite op

    let ToOperationSnapshot (op: OperationState) : OperationSnapshotDto =
        let outcome =
            match op.Outcome with
            | OperationOutcome.OperationActive -> OperationOutcomeKind.Active
            | OperationOutcome.OperationVictory -> OperationOutcomeKind.Victory
            | OperationOutcome.OperationDefeat -> OperationOutcomeKind.Defeat

        let targetSiteId = SiteManifest.toSiteId op.TargetSite
        let manifest = SiteManifest.getOrDefault targetSiteId
        let targetSiteName = manifest.DisplayName
        let targetRecipePath = manifest.RecipePath
        let targetSiteKind = SiteManifest.toRaidSiteKind op.TargetSite

        let roster =
            Simulation.FarmsteadSoldierSlots
            |> List.choose (fun slot ->
                Map.tryFind slot.Id op.Roster
                |> Option.map (fun s ->
                    { Id = ActorId.value s.Id
                      Hp = s.Hp
                      RevivedCap = s.RevivedCap
                      IsDead = s.IsDead
                      EquippedCalibre = s.EquippedCalibre
                      Food = s.Readiness.Food
                      Hydration = s.Readiness.Hydration
                      Warmth = s.Readiness.Warmth
                      Dryness = s.Readiness.Dryness
                      MedicalRestDays = s.MedicalRestDays
                      Loadout = s.Loadout }))
            |> List.toArray

        let targetSiteContainers =
            match op.Parish with
            | Some parish ->
                parish.PersistentContainers
                |> Map.toSeq
                |> Seq.map (snd >> toLootNodeSnapshotDto)
                |> Seq.toArray
            | None ->
                match Map.tryFind op.TargetSite op.Sites with
                | Some siteIntel ->
                    siteIntel.Containers
                    |> Map.toSeq
                    |> Seq.map (snd >> toLootNodeSnapshotDto)
                    |> Seq.toArray
                | None ->
                    SiteManifest.seedContainersForSite op.Seed op.TargetSite
                    |> Map.toSeq
                    |> Seq.map (snd >> toLootNodeSnapshotDto)
                    |> Seq.toArray

        let openBreachIds, destroyedFixtureIds, discoveredOccupationIds =
            match op.Parish with
            | Some parish ->
                InteropParishMapping.openBreachIds parish,
                InteropParishMapping.destroyedFixtureIds parish,
                parish.DiscoveredOccupationIds |> Set.toArray
            | None ->
                Array.empty, Array.empty, Array.empty

        let nightMinutes = op.Parish |> Option.map (fun p -> p.NightMinutes) |> Option.defaultValue 0.0f
        let dawnLightLevel = NightClock.dawnLightLevel nightMinutes
        let clockText = NightClock.formatClock24h nightMinutes

        OperationSnapshotDto(
            op.Day,
            op.MaxDays,
            op.FirstAidKits,
            op.Weather,
            targetSiteName,
            outcome,
            roster,
            op.Supplies,
            Operation.availableRifles545 op,
            op.ParishAlert,
            op.HideoutCompromise,
            Operation.expectedPatrolCount op,
            Operation.expectedQrfSeconds op,
            op.DroneCharge,
            op.HasRadioWeatherIntel,
            op.HasRadioPatrolIntel,
            Operation.expectedPatrolGoal op,
            Operation.expectedPatrolHp op,
            Operation.relocationCarryLimit op,
            Operation.currentBulkSupplyUnits op,
            op.WasForcedBugOut,
            targetSiteKind,
            targetSiteContainers,
            targetSiteId,
            targetRecipePath,
            op.Grenades,
            op.Armoury,
            op.Parish.IsSome,
            openBreachIds,
            destroyedFixtureIds,
            discoveredOccupationIds,
            InteropParishMapping.toParishStatusSnapshotDto op,
            nightMinutes,
            dawnLightLevel,
            clockText)
