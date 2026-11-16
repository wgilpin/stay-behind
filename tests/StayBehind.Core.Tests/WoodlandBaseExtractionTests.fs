module StayBehind.Core.Tests.WoodlandBaseExtractionTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private woodlandZone : BaseEntranceZone =
    { Center = Vec3.create 0.0f 0.0f 24.0f
      Radius = 4.5f
      IsWoodland = true }

let private makeWoodlandState (startCarryingBergens: bool) : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            AllowOpenExtraction = true
            BaseMoveSpeed = 5.0f
            StartCarryingBergens = startCarryingBergens
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 14.0f }
                   { Id = "soldier-2"; Position = Vec3.create 0.0f 0.0f 14.0f }
                   { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 14.0f }
                   { Id = "soldier-4"; Position = Vec3.create 4.0f 0.0f 2.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = Array.empty } |] }
    { Interop.CreateSlice1Scenario cfg with
        BaseEntrance = Some woodlandZone }

[<Fact>]
let ``Woodland_base_raid_unlocks_immediate_extract_rejects_map_edge_retreat_and_rallies_living_squad_while_marking_downed_field_casualties_lost`` () =
    // AC-1: Wearing bergens (Uncached) still exposes HasBaseEntrance = true, CanExtract = true, CanRetreatMapEdge = false.
    let uncachedState = makeWoodlandState true
    let uncachedSnap = Interop.ToSnapshot uncachedState
    Assert.True(uncachedSnap.HasBaseEntrance)
    Assert.Equal(woodlandZone, uncachedSnap.BaseEntranceZone)
    Assert.True(uncachedSnap.CanExtract)
    Assert.False(uncachedSnap.CanRetreatMapEdge)

    // OrderRetreatMapEdge and OrderRetreatSquad are ignored when woodland BaseEntrance is active.
    let retreatIgnored =
        Interop.PreviewCommands
            uncachedState
            [| PlayerCommandDto.RetreatMapEdge("soldier-1")
               PlayerCommandDto.RetreatSquad() |]
    for s in retreatIgnored.Soldiers do
        Assert.Equal(OrderKind.Hold, s.OrderKind)

    // Down soldier-4 in the field outside zone.Radius; living soldier-1..3 receive OrderExtractSquad (and OrderExtract).
    let withDowned =
        { uncachedState with
            Soldiers =
                uncachedState.Soldiers
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0 })) }

    let singleExtract = Interop.PreviewCommands withDowned [| PlayerCommandDto.Extract("soldier-1") |]
    let s1Single = singleExtract.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Single = singleExtract.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Extract, s1Single.OrderKind)
    Assert.True(s1Single.IsSprinting)
    Assert.Equal(OrderKind.Hold, s2Single.OrderKind)

    // Squad extract puts all living soldiers into Extract while leaving downed soldier-4 Hold.
    let squadExtract = Interop.PreviewCommands withDowned [| PlayerCommandDto.ExtractSquad() |]
    for id in [ "soldier-1"; "soldier-2"; "soldier-3" ] do
        let s = squadExtract.Soldiers |> Array.find (fun x -> x.Id = id)
        Assert.Equal(OrderKind.Extract, s.OrderKind)
        Assert.True(s.IsSprinting)
    let s4Preview = squadExtract.Soldiers |> Array.find (fun x -> x.Id = "soldier-4")
    Assert.Equal(OrderKind.Hold, s4Preview.OrderKind)

    // Step living soldiers south into woodlandZone (0, 0, 24) radius 4.5 -> Victory(["soldier-1"; "soldier-2"; "soldier-3"], ["soldier-4"]).
    let steerToward (pos: Vec3) = Vec3.normalize (Vec3.flattenXZ (Vec3.sub woodlandZone.Center pos))
    let mutable current = withDowned
    let firstSensors =
        SensorSnapshotDto(
            [| for id in [ "soldier-1"; "soldier-2"; "soldier-3" ] do
                   let pos = current.Soldiers.[ActorId id].Position
                   yield { ActorId = id; Steer = steerToward pos } |])
    let step1 = Interop.Step current 1.0f [| PlayerCommandDto.ExtractSquad() |] firstSensors
    current <- step1.State
    Assert.Equal(MissionOutcomeKind.InProgress, step1.Snapshot.Outcome)

    for _ in 1 .. 6 do
        if current.Outcome = InProgress then
            let sensors =
                SensorSnapshotDto(
                    [| for id in [ "soldier-1"; "soldier-2"; "soldier-3" ] do
                           let pos = current.Soldiers.[ActorId id].Position
                           yield { ActorId = id; Steer = steerToward pos } |])
            let step = Interop.Step current 1.0f Array.empty sensors
            current <- step.State

    let finalSnap = Interop.ToSnapshot current
    Assert.Equal(
        Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ], [ ActorId "soldier-4" ]),
        current.Outcome)
    Assert.Equal(MissionOutcomeKind.Victory, finalSnap.Outcome)
    Assert.Equal<string[]>([| "soldier-1"; "soldier-2"; "soldier-3" |], finalSnap.ExtractedSoldierIds)
    Assert.Equal<string[]>([| "soldier-4" |], finalSnap.LostSoldierIds)

[<Fact>]
let ``Extracting_in_Fighting_Order_forfeits_unrecovered_field_BergenCache_while_keeping_worn_bergen_and_pocket_loot`` () =
    let fieldCachePos = Vec3.create 0.0f 0.0f 6.0f
    let wornRations = { Kind = SupplyKind.Rations; Quantity = 2 }
    let cachedDemo = { Kind = SupplyKind.DemoParts; Quantity = 1 }
    let pocketMeds = { Kind = SupplyKind.Meds; Quantity = 1 }

    let baseState = makeWoodlandState true
    let cachedState =
        { baseState with
            BergenCache = CachedAt fieldCachePos
            CachedBergenLoot = [ cachedDemo ]
            Soldiers =
                baseState.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create -1.0f 0.0f 21.0f
                        CarryingBergen = true
                        CarriedBergenLoot = [ wornRations ]
                        PocketItem = Some pocketMeds }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 0.0f 0.0f 21.0f
                        CarryingBergen = false
                        CarriedBergenLoot = []
                        PocketItem = Some pocketMeds }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 1.0f 0.0f 21.0f
                        CarryingBergen = false }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0 })) }

    let snapBefore = Interop.ToSnapshot cachedState
    Assert.True(snapBefore.HasBaseEntrance)
    Assert.True(snapBefore.CanExtract)
    Assert.False(snapBefore.CanRetreatMapEdge)

    let sensors =
        SensorSnapshotDto(
            [| for id in [ "soldier-1"; "soldier-2"; "soldier-3" ] do
                   let pos = cachedState.Soldiers.[ActorId id].Position
                   yield { ActorId = id; Steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub woodlandZone.Center pos)) } |])

    let step1 = Interop.Step cachedState 1.0f [| PlayerCommandDto.ExtractSquad() |] sensors
    Assert.Equal(MissionOutcomeKind.Victory, step1.Snapshot.Outcome)
    Assert.Equal(Uncached, step1.State.BergenCache)
    Assert.Empty(step1.State.CachedBergenLoot)
    Assert.False(step1.Snapshot.HasBergenCache)
    Assert.Empty(step1.Snapshot.CachedBergenLoot)

    let s1 = step1.State.Soldiers.[ActorId "soldier-1"]
    let s2 = step1.State.Soldiers.[ActorId "soldier-2"]
    Assert.Equal<SupplyBundle list>([ wornRations ], s1.CarriedBergenLoot)
    Assert.Equal(Some pocketMeds, s1.PocketItem)
    Assert.Equal(Some pocketMeds, s2.PocketItem)

[<Fact>]
let ``Extracting_at_BaseEntranceZone_computes_BaseExposureSummary_from_enemy_LOS_and_proximity_tiers`` () =
    let makeReadyExtractState (patrolEntries: (ActorId * PatrolMemberState) list) =
        let baseState = makeWoodlandState true
        Assert.True(baseState.BaseExposure.IsNone)
        Assert.False((Interop.ToSnapshot baseState).HasBaseExposure)
        let templatePatrol = baseState.Patrol.[ActorId "patrol-1"]
        { baseState with
            Soldiers =
                baseState.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-4" then
                        { s with Hp = 0; Position = Vec3.create 0.0f 0.0f -5.0f }
                    else
                        { s with Position = Vec3.create 0.0f 0.0f 23.0f })
            Patrol =
                patrolEntries
                |> List.map (fun (id, m) -> id, { m with Id = id; Waypoints = []; MoveTarget = None; DwellRemainingSeconds = 0.0f })
                |> Map.ofList
            InitialPatrolCount = max 1 patrolEntries.Length }

    let basePatrol = (makeWoodlandState true).Patrol.[ActorId "patrol-1"]
    let runExtractStep (state: SimulationState) (sightlines: SightlineEntryDto[]) =
        let sensors =
            SensorSnapshotDto(
                [| { ActorId = "soldier-1"; Steer = Vec3.zero }
                   { ActorId = "soldier-2"; Steer = Vec3.zero }
                   { ActorId = "soldier-3"; Steer = Vec3.zero } |],
                sightlines)
        Interop.Step state 0.25f [| PlayerCommandDto.ExtractSquad() |] sensors

    // 1. Living active enemy at 12m (<= 15m) with LOS to extracted survivor -> +35 + 25 = 60.
    //    Also include a dead enemy at 5m and an EscapedOffMap runner at 8m to confirm neither counts.
    let stateNearLos =
        makeReadyExtractState
            [ ActorId "patrol-1", { basePatrol with Position = Vec3.create 0.0f 0.0f 12.0f; Hp = 60; Posture = Patrolling }
              ActorId "patrol-2", { basePatrol with Position = Vec3.create 0.0f 0.0f 19.0f; Hp = 0; Posture = Patrolling }
              ActorId "patrol-3", { basePatrol with Position = Vec3.create 0.0f 0.0f 16.0f; Hp = 60; Posture = EscapedOffMap } ]
    let stepNearLos =
        runExtractStep
            stateNearLos
            [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 11.0f } |]
    Assert.Equal(MissionOutcomeKind.Victory, stepNearLos.Snapshot.Outcome)
    Assert.True(stepNearLos.State.BaseExposure.IsSome)
    Assert.True(stepNearLos.Snapshot.HasBaseExposure)
    let expNearLos = stepNearLos.Snapshot.BaseExposure
    Assert.Equal(expNearLos, stepNearLos.State.BaseExposure.Value)
    Assert.True(expNearLos.AnySquadmateInEnemyLos)
    Assert.Equal(12.0f, expNearLos.NearestEnemyDistance, 3)
    Assert.Equal(60, expNearLos.CompromiseDelta)

    // 2. Active enemy at 22m (15 < d <= 30) without LOS to any survivor -> +0 + 12 = 12 (downed soldier-4 LOS ignored).
    let stateMidNoLos =
        makeReadyExtractState
            [ ActorId "patrol-1", { basePatrol with Position = Vec3.create 0.0f 0.0f 2.0f; Hp = 60; Posture = Patrolling } ]
    let stepMidNoLos =
        runExtractStep
            stateMidNoLos
            [| { ObserverId = "patrol-1"; TargetId = "soldier-4"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 7.0f } |]
    Assert.True(stepMidNoLos.Snapshot.HasBaseExposure)
    Assert.False(stepMidNoLos.Snapshot.BaseExposure.AnySquadmateInEnemyLos)
    Assert.Equal(22.0f, stepMidNoLos.Snapshot.BaseExposure.NearestEnemyDistance, 3)
    Assert.Equal(12, stepMidNoLos.Snapshot.BaseExposure.CompromiseDelta)

    // 3. Active enemy at 35m (> 30m) with LOS -> +35 + 0 = 35.
    let stateFarLos =
        makeReadyExtractState
            [ ActorId "patrol-1", { basePatrol with Position = Vec3.create 0.0f 0.0f -11.0f; Hp = 60; Posture = Patrolling } ]
    let stepFarLos =
        runExtractStep
            stateFarLos
            [| { ObserverId = "patrol-1"; TargetId = "soldier-2"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 34.0f } |]
    Assert.True(stepFarLos.Snapshot.HasBaseExposure)
    Assert.True(stepFarLos.Snapshot.BaseExposure.AnySquadmateInEnemyLos)
    Assert.Equal(35.0f, stepFarLos.Snapshot.BaseExposure.NearestEnemyDistance, 3)
    Assert.Equal(35, stepFarLos.Snapshot.BaseExposure.CompromiseDelta)

    // 4. Active enemy at 35m (> 30m) without LOS -> 0.
    let stepFarClean = runExtractStep stateFarLos Array.empty
    Assert.True(stepFarClean.Snapshot.HasBaseExposure)
    Assert.False(stepFarClean.Snapshot.BaseExposure.AnySquadmateInEnemyLos)
    Assert.Equal(35.0f, stepFarClean.Snapshot.BaseExposure.NearestEnemyDistance, 3)
    Assert.Equal(0, stepFarClean.Snapshot.BaseExposure.CompromiseDelta)

    // 5. No active enemies remaining -> NearestEnemyDistance = 999.0f, CompromiseDelta = 0.
    let stateNoActive =
        makeReadyExtractState
            [ ActorId "patrol-1", { basePatrol with Position = Vec3.create 0.0f 0.0f 18.0f; Hp = 0; Posture = Patrolling }
              ActorId "patrol-2", { basePatrol with Position = Vec3.create 0.0f 0.0f 20.0f; Hp = 60; Posture = EscapedOffMap } ]
    let stepNoActive =
        runExtractStep
            stateNoActive
            [| { ObserverId = "patrol-2"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 3.0f } |]
    Assert.True(stepNoActive.Snapshot.HasBaseExposure)
    Assert.False(stepNoActive.Snapshot.BaseExposure.AnySquadmateInEnemyLos)
    Assert.Equal(999.0f, stepNoActive.Snapshot.BaseExposure.NearestEnemyDistance, 3)
    Assert.Equal(0, stepNoActive.Snapshot.BaseExposure.CompromiseDelta)

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: Assembly -> unit) : unit =
    let root = findRepoRoot ()
    let binDir = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = AssemblyLoadContext("StayBehindWoodlandBaseTest", isCollectible = true)
    ctx.add_Resolving(fun loadCtx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then loadCtx.LoadFromAssemblyPath(candidate) else null)
    try
        action (ctx.LoadFromAssemblyPath(dllPath))
    finally
        ctx.Unload()

[<Fact>]
let ``SpatialSensorService_CommandController_and_TacticalHud_route_extract_to_BaseEntranceZone_and_preserve_bergen_retrieve`` () =
    let fieldCachePos = Vec3.create 2.0f 0.0f -4.0f
    let baseState = makeWoodlandState false
    let woodlandCachedState =
        { baseState with
            BergenCache = CachedAt fieldCachePos
            Soldiers =
                baseState.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Position = Vec3.create 0.0f 0.0f 12.0f; ActiveOrder = Extract }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Position = Vec3.create 2.2f 0.0f -4.0f })) }
    let woodlandUncachedSnap = Interop.ToSnapshot (makeWoodlandState true)
    let woodlandCachedSnap = Interop.ToSnapshot woodlandCachedState

    let nearEnemyState =
        { woodlandCachedState with
            Soldiers =
                woodlandCachedState.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-4" then { s with Hp = 0 }
                    else { s with Position = woodlandZone.Center })
            Patrol =
                woodlandCachedState.Patrol
                |> Map.map (fun _ m -> { m with Position = Vec3.create 0.0f 0.0f 12.0f; Waypoints = [] }) }
    let nearSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.zero }
               { ActorId = "soldier-3"; Steer = Vec3.zero } |],
            [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 12.0f } |])
    let victoryStep = Interop.Step nearEnemyState 0.25f [| PlayerCommandDto.ExtractSquad() |] nearSensors

    let legacyCfg = Interop.DefaultSlice1Config()
    let legacyState =
        { Interop.CreateSlice1Scenario { legacyCfg with AllowOpenExtraction = true; StartCarryingBergens = false } with
            BergenCache = CachedAt fieldCachePos }
    let legacySnap = Interop.ToSnapshot legacyState

    withStayBehindAssembly (fun asm ->
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        // 1. SpatialSensorService.TryResolveSoldierNavTarget routes OrderKind.Extract to BaseEntranceZone.Center when HasBaseEntrance = true
        let tryResolveNav = sensorType.GetMethod("TryResolveSoldierNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(tryResolveNav)
        let s1Woodland = woodlandCachedSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let navArgs : obj[] = [| box woodlandCachedSnap; box s1Woodland; box Vec3.zero |]
        Assert.True(tryResolveNav.Invoke(null, navArgs) :?> bool)
        Assert.Equal(woodlandZone.Center, navArgs.[2] :?> Vec3)

        // 2. CommandController.CanTriggerRetreatSquadForSnapshot returns false for woodland base and true for legacy open extraction
        let canRetreatSnap = cmdType.GetMethod("CanTriggerRetreatSquadForSnapshot", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(canRetreatSnap)
        Assert.False(canRetreatSnap.Invoke(null, [| box woodlandUncachedSnap |]) :?> bool)
        Assert.True(canRetreatSnap.Invoke(null, [| box legacySnap |]) :?> bool)

        // Ensure original CanTriggerRetreatSquad remains unambiguous
        let canRetreatLegacy = cmdType.GetMethod("CanTriggerRetreatSquad", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(canRetreatLegacy)

        // 3. Right-clicking base_entrance issues Extract; right-clicking bergen_cache moves/retrieves when HasBaseEntrance = true
        let candType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let tryRight = cmdType.GetMethod("TryResolveRightClickCommand", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(candType)
        Assert.NotNull(tryRight)

        let mkCand7 (layer: uint32) (hasBergen: bool) (hasBase: bool) (pt: Vec3) =
            Activator.CreateInstance(candType, [| box layer; box hasBergen; box false; box null; box null; box pt; box hasBase |])
        let mkArr (items: obj[]) =
            let arr = Array.CreateInstance(candType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr

        let baseHit = mkCand7 32u false true woodlandZone.Center
        let bergenHit = mkCand7 32u true false fieldCachePos
        let terrainHit = mkCand7 1u false false (Vec3.create 5.0f 0.0f 5.0f)

        let invokeRight (snap: SimulationSnapshotDto) (soldierId: string) (cands: obj[]) =
            let args : obj[] = [| box snap; box soldierId; box (mkArr cands); null |]
            let ok = tryRight.Invoke(null, args) :?> bool
            ok, args.[3] :?> PlayerCommandDto

        let okBase, cmdBase = invokeRight woodlandUncachedSnap "soldier-1" [| baseHit; terrainHit |]
        Assert.True(okBase)
        Assert.Equal(PlayerCommandKind.Extract, cmdBase.Kind)
        Assert.Equal("soldier-1", cmdBase.ActorId)

        let okFarBergen, cmdFarBergen = invokeRight woodlandCachedSnap "soldier-1" [| bergenHit; terrainHit |]
        Assert.True(okFarBergen)
        Assert.Equal(PlayerCommandKind.MoveSoldier, cmdFarBergen.Kind)
        Assert.Equal("soldier-1", cmdFarBergen.ActorId)
        Assert.Equal(fieldCachePos, cmdFarBergen.Destination)

        let okNearBergen, cmdNearBergen = invokeRight woodlandCachedSnap "soldier-2" [| bergenHit; terrainHit |]
        Assert.True(okNearBergen)
        Assert.Equal(PlayerCommandKind.RetrieveBergens, cmdNearBergen.Kind)
        Assert.Equal("soldier-2", cmdNearBergen.ActorId)

        let okLegacyBergen, cmdLegacyBergen = invokeRight legacySnap "soldier-1" [| bergenHit; terrainHit |]
        Assert.True(okLegacyBergen)
        Assert.Equal(PlayerCommandKind.Extract, cmdLegacyBergen.Kind)

        // 4. TacticalHud formatting for woodland base extraction and victory exposure
        let formatExtractionStatus = hudType.GetMethod("FormatSquadExtractionStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let formatVictorySummary = hudType.GetMethod("FormatVictoryExtractionSummaryText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatExtractionStatus)
        Assert.NotNull(formatVictorySummary)

        let uncachedHud = formatExtractionStatus.Invoke(null, [| box woodlandUncachedSnap |]) :?> string
        let cachedHud = formatExtractionStatus.Invoke(null, [| box woodlandCachedSnap |]) :?> string
        let legacyHud = formatExtractionStatus.Invoke(null, [| box legacySnap |]) :?> string
        Assert.Contains("WOODLAND", uncachedHud)
        Assert.Contains("EXTRACT", uncachedHud)
        Assert.Contains("WOODLAND", cachedHud)
        Assert.Equal("BERGEN: CACHED [EXTRACT READY]", legacyHud)

        let victoryHud = formatVictorySummary.Invoke(null, [| box victoryStep.Snapshot |]) :?> string
        Assert.Contains("EXTRACTED: 3 | LOST: 1", victoryHud)
        Assert.Contains("SPOTTED", victoryHud)
        Assert.Contains("+60%", victoryHud))

[<Fact>]
let ``Legacy_BaseEntrance_None_scenarios_preserve_BergenCache_extract_and_MapEdge_retreat`` () =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            AllowOpenExtraction = true
            BaseMoveSpeed = 5.0f
            StartCarryingBergens = true
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f }
                   { Id = "soldier-2"; Position = Vec3.create 1.0f 0.0f 12.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = Array.empty } |] }
    let initial = Interop.CreateSlice1Scenario cfg
    Assert.True(initial.BaseEntrance.IsNone)
    let initialSnap = Interop.ToSnapshot initial
    Assert.False(initialSnap.HasBaseEntrance)
    Assert.False(initialSnap.CanExtract)
    Assert.True(initialSnap.CanRetreatMapEdge)

    // Without BergenCache, OrderExtractSquad is rejected in legacy BaseEntrance = None mode.
    let rejectedExtract = Interop.PreviewCommands initial [| PlayerCommandDto.ExtractSquad() |]
    for s in rejectedExtract.Soldiers do
        Assert.Equal(OrderKind.Hold, s.OrderKind)

    // Caching bergens unlocks CanExtract and extracts to cachePos with HasBaseExposure = false.
    let cacheStep =
        Interop.Step initial 0.25f [| PlayerCommandDto.CacheBergens("soldier-1") |] (SensorSnapshotDto(Array.empty))
    Assert.True(cacheStep.Snapshot.HasBergenCache)
    Assert.True(cacheStep.Snapshot.CanExtract)
    Assert.True(cacheStep.Snapshot.CanRetreatMapEdge)

    let extractSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.create -1.0f 0.0f 0.0f } |])
    let extractStep =
        Interop.Step cacheStep.State 0.5f [| PlayerCommandDto.ExtractSquad() |] extractSensors
    Assert.Equal(MissionOutcomeKind.Victory, extractStep.Snapshot.Outcome)
    Assert.False(extractStep.Snapshot.HasBaseExposure)

    // MapEdge retreat still succeeds in BaseEntrance = None scenarios.
    let retreatSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.normalize (Vec3.sub Simulation.DefaultMapEdgeRetreatTarget (Vec3.create 1.0f 0.0f 12.0f)) } |])
    let mutable retreatState = initial
    let r1 = Interop.Step retreatState 1.0f [| PlayerCommandDto.RetreatSquad() |] retreatSensors
    retreatState <- r1.State
    for _ in 1 .. 4 do
        if retreatState.Outcome = InProgress then
            let step = Interop.Step retreatState 1.0f Array.empty retreatSensors
            retreatState <- step.State
    Assert.Equal(MissionOutcomeKind.Retreated, (Interop.ToSnapshot retreatState).Outcome)

    // Verify StayBehind.Core F# files remain Godot-free
    let root = findRepoRoot ()
    for fsFile in Directory.GetFiles(Path.Combine(root, "src", "StayBehind.Core"), "*.fs") do
        let content = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", content, StringComparison.OrdinalIgnoreCase)


