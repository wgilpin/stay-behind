namespace StayBehind.Core

open System
open System.Collections.Generic
open System.Runtime.InteropServices

module Interop =
    module CameraMath =
        let DefaultConfig () : CameraRigConfigDto =
            { YawDegrees = 45.0f
              PanSpeed = 18.0f
              ZoomStep = 2.0f
              MinOrthoSize = 8.0f
              MaxOrthoSize = 40.0f
              Bounds = MapBounds.create -28.0f 28.0f -28.0f 28.0f }

        let StepPan
            (target: Vec3)
            (screenInput: Vec2)
            (yawDegrees: float32)
            (panSpeed: float32)
            (deltaSeconds: float32)
            (bounds: MapBounds)
            : Vec3 =
            let clamped = MapBounds.clampXZ bounds target
            if deltaSeconds <= 0.0f || panSpeed <= 0.0f || Vec2.lengthSq screenInput <= 1e-6f then
                clamped
            else
                let dir = Vec2.normalize screenInput
                let yawRad = yawDegrees * (MathF.PI / 180.0f)
                let cosY = MathF.Cos(yawRad)
                let sinY = MathF.Sin(yawRad)
                let deltaX = (dir.X * cosY - dir.Y * sinY) * panSpeed * deltaSeconds
                let deltaZ = (-dir.X * sinY - dir.Y * cosY) * panSpeed * deltaSeconds
                let next = Vec3.create (clamped.X + deltaX) target.Y (clamped.Z + deltaZ)
                MapBounds.clampXZ bounds next

        let StepZoom
            (currentOrthoSize: float32)
            (zoomDelta: float32)
            (minOrthoSize: float32)
            (maxOrthoSize: float32)
            : float32 =
            let lo = MathF.Min(minOrthoSize, maxOrthoSize)
            let hi = MathF.Max(minOrthoSize, maxOrthoSize)
            Math.Clamp(currentOrthoSize + zoomDelta, lo, hi)

    let DefaultConfig () : ScenarioConfigDto =
        InteropSimulationConfigs.DefaultConfig ()

    let DefaultPatrolConfig () : PatrolScenarioConfigDto =
        InteropSimulationConfigs.DefaultPatrolConfig ()

    let DefaultCombatConfig () : CombatScenarioConfigDto =
        InteropSimulationConfigs.DefaultCombatConfig ()

    let DefaultPatrolAiConfig () : PatrolAiScenarioConfigDto =
        InteropSimulationConfigs.DefaultPatrolAiConfig ()

    let DefaultSurvivalConfig () : SurvivalScenarioConfigDto =
        InteropSimulationConfigs.DefaultSurvivalConfig ()

    let CreateSlice1ConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        InteropSimulationConfigs.CreateSlice1ConfigForGoal goal

    let DefaultSlice1Config () : Slice1ScenarioConfigDto =
        InteropSimulationConfigs.DefaultSlice1Config ()

    let CreateRoadsideRelayConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        InteropSimulationConfigs.CreateRoadsideRelayConfigForGoal goal

    let DefaultRoadsideRelayConfig () : Slice1ScenarioConfigDto =
        InteropSimulationConfigs.DefaultRoadsideRelayConfig ()

    let ToSnapshot (state: SimulationState) : SimulationSnapshotDto =
        InteropSnapshotMapping.ToSnapshot state

    let PreviewCommands (state: SimulationState) (commands: IReadOnlyList<PlayerCommandDto>) : SimulationSnapshotDto =
        InteropStepMapping.PreviewCommands state commands

    let CreateScenario (config: ScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreateScenario config

    let CreatePatrolScenario (config: PatrolScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreatePatrolScenario config

    let CreateCombatScenario (config: CombatScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreateCombatScenario config

    let CreatePatrolAiScenario (config: PatrolAiScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreatePatrolAiScenario config

    let CreateSurvivalScenario (config: SurvivalScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreateSurvivalScenario config

    let CreateSlice1Scenario (config: Slice1ScenarioConfigDto) : SimulationState =
        InteropSimulationConfigs.CreateSlice1Scenario config

    let CreateScenarioFromMapDefinition (definition: RaidMapDefinitionDto) : SimulationState =
        InteropSimulationConfigs.CreateScenarioFromMapDefinition definition

    let Step
        (state: SimulationState)
        (deltaSeconds: float32)
        (commands: IReadOnlyList<PlayerCommandDto>)
        (sensors: SensorSnapshotDto)
        : StepResultDto =
        InteropStepMapping.Step state deltaSeconds commands sensors

    let StageBreachOperator (state: SimulationState) (actorId: string) (pos: Vec3) : SimulationState =
        let aid = ActorId actorId
        { state with
            Soldiers =
                state.Soldiers
                |> Map.change aid (Option.map (fun s ->
                    { s with
                        Position = pos
                        ActiveOrder = Hold
                        ActiveInteraction = None }))
            Patrol = Map.empty }

    let StageOperatorKeepPatrol (state: SimulationState) (actorId: string) (pos: Vec3) : SimulationState =
        let aid = ActorId actorId
        { state with
            Soldiers =
                state.Soldiers
                |> Map.change aid (Option.map (fun s ->
                    { s with
                        Position = pos
                        ActiveOrder = Hold
                        ActiveInteraction = None })) }

    let CreateNewOperation () : OperationState =
        InteropOperation.CreateNewOperation ()

    let CreateNewParishOperation () : OperationState =
        InteropOperation.CreateNewParishOperation ()

    let CreateNewParishOperationWithSeed (seed: uint32) : OperationState =
        InteropOperation.CreateNewParishOperationWithSeed seed

    let TryGetParishBlueprint (op: OperationState, [<Out>] blueprint: byref<ParishBlueprintDto>) : bool =
        InteropOperation.TryGetParishBlueprint(op, &blueprint)

    let TryGetParishState (op: OperationState, [<Out>] parishState: byref<ParishStateDto>) : bool =
        InteropOperation.TryGetParishState(op, &parishState)

    let GetSabotageGraphSnapshot (op: OperationState) : SabotageGraphSnapshotDto =
        InteropOperation.GetSabotageGraphSnapshot op

    let SetVhfLureArmed (op: OperationState) (armed: bool) : OperationState =
        InteropOperation.SetVhfLureArmed op armed

    let RecordDiscoveredOccupationIds (state: SimulationState) (ids: IEnumerable<string>) : SimulationState =
        if isNull ids then
            state
        else
            let nextSet =
                ids
                |> Seq.fold
                    (fun acc id ->
                        if String.IsNullOrWhiteSpace id then acc else Set.add (id.Trim()) acc)
                    state.DiscoveredOccupationIds
            if nextSet.Count = state.DiscoveredOccupationIds.Count then
                state
            else
                { state with DiscoveredOccupationIds = nextSet }

    let BeginRaid (op: OperationState) : SimulationState =
        InteropOperation.BeginRaid op

    let BeginRaidWithMap (op: OperationState) (definition: RaidMapDefinitionDto) : SimulationState =
        InteropOperation.BeginRaidWithMap op definition

    let ResolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        InteropOperation.ResolveRaid op raid

    let StepHideoutColdRest (op: OperationState) : OperationState =
        InteropOperation.StepHideoutColdRest op

    let CreateHideoutDayPlan (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        InteropOperation.CreateHideoutDayPlan cookHotMeal dryKit chargeDrone

    let CreateHideoutDayPlanWithMedicalAndRadio
        (cookHotMeal: bool)
        (dryKit: bool)
        (chargeDrone: bool)
        (treatSoldierIds: IReadOnlyList<string>)
        (radioMode: RadioMode)
        : HideoutDayPlan =
        InteropOperation.CreateHideoutDayPlanWithMedicalAndRadio cookHotMeal dryKit chargeDrone treatSoldierIds radioMode

    let SetPlanStoveTasks (plan: HideoutDayPlan) (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        InteropOperation.SetPlanStoveTasks plan cookHotMeal dryKit chargeDrone

    let SetPlanTreatSoldier (plan: HideoutDayPlan) (actorId: string) (enabled: bool) : HideoutDayPlan =
        InteropOperation.SetPlanTreatSoldier plan actorId enabled

    let SetPlanRadioMode (plan: HideoutDayPlan) (radioMode: RadioMode) : HideoutDayPlan =
        InteropOperation.SetPlanRadioMode plan radioMode

    let StepHideoutDay (plan: HideoutDayPlan) (op: OperationState) : OperationState =
        InteropOperation.StepHideoutDay plan op

    let RelocateHideout (op: OperationState) : OperationState =
        InteropOperation.RelocateHideout op

    let PreviewHideoutDayPlan (plan: HideoutDayPlan) (op: OperationState) : HideoutDayPlanPreviewDto =
        InteropOperation.PreviewHideoutDayPlan plan op

    let PreviewHideoutDayPlanFromSnapshot
        (plan: HideoutDayPlan)
        (snapshot: OperationSnapshotDto)
        : HideoutDayPlanPreviewDto =
        InteropOperation.PreviewHideoutDayPlanFromSnapshot plan snapshot

    let ToggleSoldierCalibre (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.ToggleSoldierCalibre actorId op

    let AvailableFragGrenades (op: OperationState) : int =
        InteropOperation.AvailableFragGrenades op

    let AssignSoldierPrimaryWeapon (actorId: string) (weapon: PrimaryWeaponKind) (op: OperationState) : OperationState =
        InteropOperation.AssignSoldierPrimaryWeapon actorId weapon op

    let CycleSoldierPrimaryWeapon (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.CycleSoldierPrimaryWeapon actorId op

    let AssignSoldierSidearm (actorId: string) (equip: bool) (op: OperationState) : OperationState =
        InteropOperation.AssignSoldierSidearm actorId equip op

    let ToggleSoldierSidearm (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.ToggleSoldierSidearm actorId op

    let AssignSoldierDagger (actorId: string) (equip: bool) (op: OperationState) : OperationState =
        InteropOperation.AssignSoldierDagger actorId equip op

    let ToggleSoldierDagger (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.ToggleSoldierDagger actorId op

    let AssignSoldierEntryTool (actorId: string) (tool: EntryToolKind) (op: OperationState) : OperationState =
        InteropOperation.AssignSoldierEntryTool actorId tool op

    let CycleSoldierEntryTool (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.CycleSoldierEntryTool actorId op

    let AdjustSoldierOrdnance (actorId: string) (kind: LoadoutOrdnanceKind) (delta: int) (op: OperationState) : OperationState =
        InteropOperation.AdjustSoldierOrdnance actorId kind delta op

    let CycleSoldierOrdnance (actorId: string) (op: OperationState) : OperationState =
        InteropOperation.CycleSoldierOrdnance actorId op

    let TargetSiteKind (op: OperationState) : RaidSiteKind =
        InteropOperation.TargetSiteKind op

    let TargetSiteId (op: OperationState) : string =
        InteropOperation.TargetSiteId op

    let SelectTargetSite (op: OperationState, site: RaidSiteKind) : OperationState =
        InteropOperation.SelectTargetSite(op, site)

    let SelectTargetSiteById (op: OperationState, siteId: string) : OperationState =
        InteropOperation.SelectTargetSiteById(op, siteId)

    let CycleTargetSite (op: OperationState) : OperationState =
        InteropOperation.CycleTargetSite op

    let ToOperationSnapshot (op: OperationState) : OperationSnapshotDto =
        InteropOperation.ToOperationSnapshot op

    let SetHideoutCompromiseForTest (op: OperationState) (compromise: int) : OperationState =
        { op with HideoutCompromise = Math.Clamp(compromise, 0, 100) }

    let StagePatrolMemberForTest (state: SimulationState) (patrolId: string) (position: Vec3) : SimulationState =
        let targetId = ActorId patrolId
        let clamped = MapBounds.clampXZ state.MapBounds position
        let nextPos = Vec3.create clamped.X position.Y clamped.Z
        let nextPatrol =
            state.Patrol
            |> Map.change targetId (Option.map (fun m ->
                { m with
                    Position = nextPos
                    MoveTarget = None
                    DwellRemainingSeconds = 0.0f }))
        { state with Patrol = nextPatrol }

    let EliminateRemainingEnemyForceForTest (state: SimulationState) : SimulationState =
        let nextPatrol =
            state.Patrol
            |> Map.map (fun _ m ->
                if m.Hp > 0 then { m with Hp = 0; MoveTarget = None } else m)
        let nextReserve =
            if ParishIds.isParishSiteId state.SiteId then 0 else state.RemainingGarrisonReserve
        { state with
            Patrol = nextPatrol
            RemainingGarrisonReserve = nextReserve }
