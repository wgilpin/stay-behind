module StayBehind.Core.Tests.PatrolFallbackWipeTests

open System
open System.Globalization
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

[<Fact>]
let ``Slice1_patrol_spawns_with_two_hit_60_HP_durability_against_35_damage_squad_rifles`` () =
    for goal in [ PatrolGoalKind.Bivouac; PatrolGoalKind.VillageSweep ] do
        let cfg = Interop.CreateSlice1ConfigForGoal goal
        Assert.Equal(60, cfg.PatrolHp)
        Assert.Equal(35, cfg.WeaponDamage)

        let singleCfg : Slice1ScenarioConfigDto =
            { cfg with
                StartCarryingBergens = false
                DroneOperatorId = ""
                InitialRoe = SquadRoe.WeaponsHold
                Seed = 101u
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
                Patrol =
                    [| { Id = "patrol-1"
                         Position = Vec3.create 0.0f 0.0f -6.0f
                         Waypoints = [| Vec3.create 0.0f 0.0f -6.0f |] } |] }

        let state0 = Interop.CreateSlice1Scenario singleCfg
        let snap0 = Interop.ToSnapshot state0
        let p0 = Assert.Single(snap0.Patrol)
        Assert.Equal(60, p0.Hp)

        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"
                     TargetId = "patrol-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 6.0f } |])

        // Step until soldier-1 lands first 35-damage hit
        let mutable state = state0
        let mutable firstHitSnap : SimulationSnapshotDto option = None
        let mutable firstHitDowned = false
        let mutable ticks = 0
        while firstHitSnap.IsNone && ticks < 30 do
            ticks <- ticks + 1
            let step = Interop.Step state 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
            state <- step.State
            if step.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1") then
                firstHitSnap <- Some step.Snapshot
                firstHitDowned <- step.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

        Assert.True(firstHitSnap.IsSome, $"Expected first hit on patrol-1 in {goal}")
        Assert.False(firstHitDowned, "First 35-damage hit must NOT down 60 HP patrol")
        let pAfterHit1 = Assert.Single(firstHitSnap.Value.Patrol)
        Assert.Equal(25, pAfterHit1.Hp)

        // Step until second 35-damage hit drops patrol-1 from 25 HP -> 0 HP with ActorDowned
        let mutable secondHitSnap : SimulationSnapshotDto option = None
        let mutable secondHitDowned = false
        ticks <- 0
        while secondHitSnap.IsNone && ticks < 30 do
            ticks <- ticks + 1
            let step = Interop.Step state 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] sensors
            state <- step.State
            if step.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1") then
                secondHitSnap <- Some step.Snapshot
                secondHitDowned <- step.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")

        Assert.True(secondHitSnap.IsSome, $"Expected second hit on patrol-1 in {goal}")
        Assert.True(secondHitDowned, "Second 35-damage hit must emit ActorDowned")
        let pAfterHit2 = Assert.Single(secondHitSnap.Value.Patrol)
        Assert.Equal(0, pAfterHit2.Hp)

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private parseFloatArray (raw: string) =
    raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun s -> Single.Parse(s.Trim(), CultureInfo.InvariantCulture))

let private pointToSegmentDistanceSqXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) =
    let abx = bx - ax
    let abz = bz - az
    let apx = px - ax
    let apz = pz - az
    let lenSq = abx * abx + abz * abz
    let t = if lenSq <= 1e-8f then 0.0f else Math.Clamp((apx * abx + apz * abz) / lenSq, 0.0f, 1.0f)
    let cx = ax + t * abx - px
    let cz = az + t * abz - pz
    cx * cx + cz * cz

let private pointInTriangleXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    let sign (x1: float32) (z1: float32) (x2: float32) (z2: float32) (x3: float32) (z3: float32) =
        (x1 - x3) * (z2 - z3) - (x2 - x3) * (z1 - z3)
    let d1 = sign px pz ax az bx bz
    let d2 = sign px pz bx bz cx cz
    let d3 = sign px pz cx cz ax az
    let hasNeg = (d1 < -1e-5f) || (d2 < -1e-5f) || (d3 < -1e-5f)
    let hasPos = (d1 > 1e-5f) || (d2 > 1e-5f) || (d3 > 1e-5f)
    not (hasNeg && hasPos)

let private pointToTriangleDistanceXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    if pointInTriangleXZ px pz ax az bx bz cx cz then 0.0f
    else
        let d1 = pointToSegmentDistanceSqXZ px pz ax az bx bz
        let d2 = pointToSegmentDistanceSqXZ px pz bx bz cx cz
        let d3 = pointToSegmentDistanceSqXZ px pz cx cz ax az
        MathF.Sqrt(MathF.Min(d1, MathF.Min(d2, d3)))

let private decodeGridMapCells (gmBlock: string) =
    let m = Regex("""PackedInt32Array\(([^)]+)\)""").Match(gmBlock)
    if not m.Success then Array.empty
    else
        let raw =
            m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
        [| for i in 0 .. 3 .. raw.Length - 3 do
               let xy = raw.[i]
               let zWord = raw.[i + 1]
               let ix = int (int16 (xy &&& 0xFFFF))
               let iz = int (int16 (zWord &&& 0xFFFF))
               yield float32 ix + 0.5f, float32 iz + 0.5f |]

let private buildFullSightlines (snap: SimulationSnapshotDto) =
    [| for s in snap.Soldiers do
           if s.Hp > 0 then
               for p in snap.Patrol do
                   if p.Hp > 0 then
                       let d = Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ p.Position)
                       yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d }
                       yield { ObserverId = p.Id; TargetId = s.Id; HasLineOfSight = true; TargetCover = s.CoverGrade; Distance = d } |]

let private downPatrolTarget (targetId: string) (shooterId: string) (state0: SimulationState) =
    let mutable state = state0
    let mutable ticks = 0
    while (Interop.ToSnapshot state).Patrol |> Array.exists (fun p -> p.Id = targetId && p.Hp > 0) && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let sightlines = buildFullSightlines snap
        let cmds =
            [| PlayerCommandDto.Attack(shooterId, targetId)
               if shooterId <> "soldier-2" then PlayerCommandDto.Attack("soldier-2", targetId) |]
        let step = Interop.Step state 0.6f cmds (SensorSnapshotDto(Array.empty, sightlines))
        state <- step.State
    state

[<Fact>]
let ``Two_or_more_casualties_trigger_one_time_Fallback_to_deeper_farmstead_before_Regrouped_combat`` () =
    // 1. Validate northern fallback rally coordinates against baked NavigationMesh_farmstead and FarmsteadSlice1 obstacles/cover
    let repoRoot = findRepoRoot ()
    let tscnText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn"))
    let navMatch = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""").Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success && polysMatch.Success)
    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts = [| for i in 0 .. 3 .. coords.Length - 3 -> coords.[i], coords.[i + 2] |]
    let triangles =
        Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(([^)]+)\)")
        |> Seq.cast<Match>
        |> Seq.collect (fun m ->
            let idx =
                m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
            [| for k in 1 .. idx.Length - 2 -> idx.[0], idx.[k], idx.[k + 1] |])
        |> Seq.toArray
    let gmMatch = Regex("""\[node name="CoverGridMap" type="GridMap" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""").Match(tscnText)
    Assert.True(gmMatch.Success)
    let coverCells = decodeGridMapCells gmMatch.Value

    Assert.True(Ai.NorthernFarmsteadFallbackRallyPoints.Length >= 4)
    for i, rp in Ai.NorthernFarmsteadFallbackRallyPoints |> Array.indexed do
        Assert.True(rp.Z >= -20.5f && rp.Z <= -14.5f, $"Rally point [{i}] Z={rp.Z} outside northern farmstead band -20.5..-14.5")
        let minNavDist =
            triangles
            |> Array.map (fun (i0, i1, i2) ->
                let ax, az = verts.[i0]
                let bx, bz = verts.[i1]
                let cx, cz = verts.[i2]
                pointToTriangleDistanceXZ rp.X rp.Z ax az bx bz cx cz)
            |> Array.min
        Assert.True(minNavDist <= 0.6f, $"Rally point [{i}] ({rp.X}, {rp.Z}) is {minNavDist:F3}m from NavigationMesh_farmstead")
        Assert.False(rp.X >= -6.0f && rp.X <= 0.0f && rp.Z >= -12.25f && rp.Z <= -7.75f, $"Rally [{i}] inside FarmShed")
        Assert.False(rp.X >= 5.0f && rp.X <= 12.0f && rp.Z >= -18.0f && rp.Z <= -13.0f, $"Rally [{i}] inside BarnOutbuilding")
        Assert.False(coverCells |> Array.exists (fun (cx, cz) -> MathF.Abs(rp.X - cx) < 0.65f && MathF.Abs(rp.Z - cz) < 0.65f), $"Rally [{i}] overlaps Cover")
        for j in i + 1 .. Ai.NorthernFarmsteadFallbackRallyPoints.Length - 1 do
            let sep = Vec3.distance (Vec3.flattenXZ rp) (Vec3.flattenXZ Ai.NorthernFarmsteadFallbackRallyPoints.[j])
            Assert.True(sep >= 2.0f, $"Rally points [{i}] and [{j}] too close: {sep:F2}m")

    // 2. Arrival-triggered FallingBack -> Regrouped scenario
    let baseCfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.VillageSweep
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Seed = 42u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -1.0f 0.0f 2.0f }
                   { Id = "soldier-2"; Position = Vec3.create 1.0f 0.0f 2.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -4.0f 0.0f -8.0f; Waypoints = [| Vec3.create -4.0f 0.0f -8.0f |] }
                   { Id = "patrol-2"; Position = Vec3.create -1.0f 0.0f -8.0f; Waypoints = [| Vec3.create -1.0f 0.0f -8.0f |] }
                   { Id = "patrol-3"; Position = Vec3.create 2.0f 0.0f -9.0f; Waypoints = [| Vec3.create 2.0f 0.0f -9.0f |] }
                   { Id = "patrol-4"; Position = Vec3.create 5.0f 0.0f -9.5f; Waypoints = [| Vec3.create 5.0f 0.0f -9.5f |] }
                   { Id = "patrol-5"; Position = Vec3.create -6.0f 0.0f -10.0f; Waypoints = [| Vec3.create -6.0f 0.0f -10.0f |] }
                   { Id = "patrol-6"; Position = Vec3.create 8.0f 0.0f -10.0f; Waypoints = [| Vec3.create 8.0f 0.0f -10.0f |] } |] }

    let state0 = Interop.CreateSlice1Scenario cfg
    Assert.Equal(PatrolFallbackState.NotTriggered, (Interop.ToSnapshot state0).PatrolFallbackState)

    // 1st casualty leaves PatrolFallbackState = NotTriggered
    let stateAfter1Down = downPatrolTarget "patrol-1" "soldier-1" state0
    let snapAfter1Down = Interop.ToSnapshot stateAfter1Down
    Assert.Equal(PatrolFallbackState.NotTriggered, snapAfter1Down.PatrolFallbackState)
    Assert.False(snapAfter1Down.IsPatrolRouted)

    // 2nd casualty triggers FallingBack for all 4 living survivors
    let stateAtFallbackStart = downPatrolTarget "patrol-2" "soldier-1" stateAfter1Down
    let snapFallback0 = Interop.ToSnapshot stateAtFallbackStart
    Assert.Equal(PatrolFallbackState.FallingBack, snapFallback0.PatrolFallbackState)
    Assert.False(snapFallback0.IsPatrolRouted)

    let survivorsStart = snapFallback0.Patrol |> Array.filter (fun p -> p.Hp > 0)
    Assert.Equal(4, survivorsStart.Length)
    let assignedTargets = System.Collections.Generic.HashSet<Vec3>()
    for s in survivorsStart do
        Assert.Equal(PatrolPostureKind.FallingBack, s.Posture)
        Assert.True(s.HasMoveTarget, $"Survivor {s.Id} should have fallback MoveTarget")
        Assert.True(s.MoveTarget.Z <= -14.5f && s.MoveTarget.Z >= -20.5f, $"Unexpected fallback MoveTarget Z={s.MoveTarget.Z}")
        Assert.Equal(CoverGrade.None, s.CoverGrade)
        Assert.Equal(SoldierStance.Standing, s.Stance)
        Assert.True(assignedTargets.Add(s.MoveTarget), $"Expected distinct fallback rally point per survivor; duplicate {s.MoveTarget}")

    // Advance one tick with NavSteer to verify 1.25x speed and fire-holding during FallingBack
    let dtCheck = 0.25f
    let steers0 =
        [| for s in survivorsStart ->
               { ActorId = s.Id; Steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub s.MoveTarget s.Position)) } |]
    let stepCheck = Interop.Step stateAtFallbackStart dtCheck Array.empty (SensorSnapshotDto(steers0, buildFullSightlines snapFallback0))
    let patrolShotsDuringFallback =
        stepCheck.Events
        |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-", StringComparison.Ordinal))
    Assert.Empty(patrolShotsDuringFallback)
    for sBefore in survivorsStart do
        let sAfter = stepCheck.Snapshot.Patrol |> Array.find (fun p -> p.Id = sBefore.Id)
        let moved = Vec3.distance (Vec3.flattenXZ sBefore.Position) (Vec3.flattenXZ sAfter.Position)
        let expectedDist = min (Vec3.distance (Vec3.flattenXZ sBefore.Position) (Vec3.flattenXZ sBefore.MoveTarget)) (cfg.BaseMoveSpeed * 1.25f * dtCheck)
        Assert.InRange(moved, expectedDist - 0.05f, expectedDist + 0.05f)

    // Keep stepping until survivors arrive within 1.5m of rally points -> transitions permanently to Regrouped
    let mutable state = stepCheck.State
    let mutable fallbackLoop = 0
    while (Interop.ToSnapshot state).PatrolFallbackState = PatrolFallbackState.FallingBack && fallbackLoop < 30 do
        fallbackLoop <- fallbackLoop + 1
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.Hp > 0 && p.HasMoveTarget then
                       yield { ActorId = p.Id; Steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)) } |]
        let res = Interop.Step state 0.25f Array.empty (SensorSnapshotDto(steers, buildFullSightlines snap))
        if res.Snapshot.PatrolFallbackState = PatrolFallbackState.FallingBack then
            Assert.Empty(res.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-", StringComparison.Ordinal)))
        state <- res.State

    let snapRegrouped = Interop.ToSnapshot state
    Assert.Equal(PatrolFallbackState.Regrouped, snapRegrouped.PatrolFallbackState)
    Assert.False(snapRegrouped.IsPatrolRouted)
    for p in snapRegrouped.Patrol |> Array.filter (fun p -> p.Hp > 0) do
        Assert.Equal(PatrolPostureKind.Engaging, p.Posture)

    // Once Regrouped, feeding nearby cover + sightline causes survivors to seek cover / resume firing
    let mutable patrolFiredAfterRegroup = false
    let mutable regroupSteps = 0
    while not patrolFiredAfterRegroup && regroupSteps < 20 do
        regroupSteps <- regroupSteps + 1
        let snap = Interop.ToSnapshot state
        let nearby : NearbyCoverEntryDto[] =
            [| for p in snap.Patrol do
                   if p.Hp > 0 then
                       yield
                           { ActorId = p.Id
                             Position = Vec3.create p.Position.X 0.0f (p.Position.Z + 0.3f)
                             Grade = CoverGrade.High
                             Normal = Vec3.create 0.0f 0.0f 1.0f } |]
        let steers =
            [| for p in snap.Patrol do
                   if p.Hp > 0 && p.HasMoveTarget then
                       yield { ActorId = p.Id; Steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)) } |]
        let res =
            Interop.Step
                state
                0.25f
                Array.empty
                (SensorSnapshotDto(steers, buildFullSightlines snap, Array.empty, nearby))
        if res.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-", StringComparison.Ordinal)) then
            patrolFiredAfterRegroup <- true
        state <- res.State
    Assert.True(patrolFiredAfterRegroup, "Regrouped patrol survivors must resume firing")

    // Additional casualties while Regrouped (3/6) must NOT re-trigger FallingBack
    let stateAfter3Down = downPatrolTarget "patrol-3" "soldier-1" state
    Assert.Equal(PatrolFallbackState.Regrouped, (Interop.ToSnapshot stateAfter3Down).PatrolFallbackState)
    Assert.False((Interop.ToSnapshot stateAfter3Down).IsPatrolRouted)

    // 3. Timeout fallback transition (8.0s without reaching rally point) also enters Regrouped permanently
    let mutable timeoutState = stateAtFallbackStart
    for _ in 1 .. 16 do
        let step = Interop.Step timeoutState 0.5f Array.empty (SensorSnapshotDto(Array.empty, buildFullSightlines (Interop.ToSnapshot timeoutState)))
        timeoutState <- step.State
    let timeoutSnap = Interop.ToSnapshot timeoutState
    Assert.Equal(PatrolFallbackState.Regrouped, timeoutSnap.PatrolFallbackState)
    for p in timeoutSnap.Patrol |> Array.filter (fun p -> p.Hp > 0) do
        Assert.Equal(PatrolPostureKind.Engaging, p.Posture)

[<Fact>]
let ``Extraction_remains_locked_at_four_and_five_kills_and_unlocks_only_on_full_patrol_wipe`` () =
    let cfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let fastExtractCfg : Slice1ScenarioConfigDto =
        { cfg with
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Seed = 99u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 2.5f 0.0f -9.0f }
                   { Id = "soldier-2"; Position = Vec3.create 3.5f 0.0f -9.0f } |] }

    let mutable state = Interop.CreateSlice1Scenario fastExtractCfg
    // Cache bergens first so CacheRequirement does not mask the patrol-wipe gate
    let mutable cacheTicks = 0
    while (Interop.ToSnapshot state).HasBergenCache |> not && cacheTicks < 10 do
        cacheTicks <- cacheTicks + 1
        let step = Interop.Step state 0.5f [| PlayerCommandDto.CacheBergens("soldier-1") |] (SensorSnapshotDto(Array.empty))
        state <- step.State
    Assert.True((Interop.ToSnapshot state).HasBergenCache)

    // Make squad resilient for controlled kill progression
    let resilientSoldiers =
        state.Soldiers |> Map.map (fun _ s -> { s with Hp = 1000 })
    state <- { state with Soldiers = resilientSoldiers }

    // Down 4 of 6 patrol members (2 alive)
    for pid in [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4" ] do
        state <- downPatrolTarget pid "soldier-1" state

    let snapAt4 = Interop.ToSnapshot state
    Assert.Equal(4, snapAt4.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length)
    Assert.False(snapAt4.IsPatrolRouted)

    // Let Fallback finish into Regrouped if still FallingBack
    let mutable stepCount = 0
    while (Interop.ToSnapshot state).PatrolFallbackState = PatrolFallbackState.FallingBack && stepCount < 20 do
        stepCount <- stepCount + 1
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.Hp > 0 && p.HasMoveTarget then
                       yield { ActorId = p.Id; Steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)) } |]
        let res = Interop.Step state 0.5f Array.empty (SensorSnapshotDto(steers, buildFullSightlines snap))
        state <- res.State

    // At 4/6 down: still not routed, OrderExtract & OrderExtractSquad rejected, survivors continue fighting
    let stepExtract4 =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.Extract("soldier-1"); PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty, buildFullSightlines (Interop.ToSnapshot state)))
    state <- stepExtract4.State
    Assert.False(stepExtract4.Snapshot.IsPatrolRouted)
    Assert.Equal(MissionOutcomeKind.InProgress, stepExtract4.Snapshot.Outcome)
    Assert.Empty(stepExtract4.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted || e.Kind = SimEventKind.SquadExtracted))
    for p in stepExtract4.Snapshot.Patrol |> Array.filter (fun p -> p.Hp > 0) do
        Assert.Equal(PatrolPostureKind.Engaging, p.Posture)

    // Down 5th patrol member (5/6 down, 1 survivor alive)
    state <- downPatrolTarget "patrol-5" "soldier-1" state
    let snapAt5 = Interop.ToSnapshot state
    Assert.Equal(5, snapAt5.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length)
    Assert.False(snapAt5.IsPatrolRouted)

    let stepExtract5 =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.Extract("soldier-1"); PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty, buildFullSightlines snapAt5))
    state <- stepExtract5.State
    Assert.False(stepExtract5.Snapshot.IsPatrolRouted)
    Assert.Equal(MissionOutcomeKind.InProgress, stepExtract5.Snapshot.Outcome)
    Assert.Empty(stepExtract5.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted || e.Kind = SimEventKind.SquadExtracted))
    let p6 = stepExtract5.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.True(p6.Hp > 0)
    Assert.Equal(PatrolPostureKind.Engaging, p6.Posture)

    // Down 6th patrol member (6/6 eliminated, 0 alive) -> PatrolRouted fires ONCE & IsPatrolRouted = true
    let mutable routEventsSeen = 0
    let mutable ticks = 0
    while (Interop.ToSnapshot state).Patrol |> Array.exists (fun p -> p.Id = "patrol-6" && p.Hp > 0) && ticks < 20 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let res = Interop.Step state 0.6f [| PlayerCommandDto.Attack("soldier-1", "patrol-6") |] (SensorSnapshotDto(Array.empty, buildFullSightlines snap))
        routEventsSeen <- routEventsSeen + (res.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted) |> Array.length)
        state <- res.State

    let wipedSnap = Interop.ToSnapshot state
    Assert.Equal(6, wipedSnap.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length)
    Assert.True(wipedSnap.IsPatrolRouted)
    Assert.Equal(1, routEventsSeen)

    // Subsequent step must NOT emit a duplicate PatrolRouted event
    let postWipe = Interop.Step state 0.25f Array.empty (SensorSnapshotDto(Array.empty))
    state <- postWipe.State
    Assert.Empty(postWipe.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted))

    // OrderExtractSquad rallies living squadmates to CachedAt and completes Victory
    let cachePos = wipedSnap.BergenCachePosition
    let mutable issued = false
    let mutable extractTicks = 0
    while (Interop.ToSnapshot state).Outcome = MissionOutcomeKind.InProgress && extractTicks < 40 do
        extractTicks <- extractTicks + 1
        let snap = Interop.ToSnapshot state
        let cmds =
            if not issued then
                issued <- true
                [| PlayerCommandDto.ExtractSquad() |]
            else Array.empty
        let steers =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       let d = Vec3.flattenXZ (Vec3.sub cachePos s.Position)
                       if Vec3.lengthSq d > 1e-4f then
                           yield { ActorId = s.Id; Steer = Vec3.normalize d } |]
        let res = Interop.Step state 0.5f cmds (SensorSnapshotDto(steers))
        state <- res.State

    let finalSnap = Interop.ToSnapshot state
    Assert.Equal(MissionOutcomeKind.Victory, finalSnap.Outcome)
    Assert.Equal(2, finalSnap.ExtractedSoldierIds.Length)
    Assert.Empty(finalSnap.LostSoldierIds)

[<Fact>]
let ``Fallback_and_full_wipe_HUD_presenter_and_audio_contracts_work_end_to_end`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let hudTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    Assert.Contains("text = \"PATROL ELIMINATED\"", hudTscn)

    let presenterCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs"))
    Assert.Contains("PatrolPostureKind.FallingBack", presenterCs)
    Assert.Contains("EXTRACT [E / RMB]", presenterCs)

    let audioCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "CombatAudioPresenter.cs"))
    Assert.Contains("SimEventKind.PatrolRouted", audioCs)
    Assert.Contains("sting_patrol_routed", audioCs)

    let sensorCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    Assert.Contains("PatrolPostureKind.FallingBack", sensorCs)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindFallbackWipeTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        // SimulationHost exposes CurrentPatrolFallbackState
        let fallbackProp = hostType.GetProperty("CurrentPatrolFallbackState", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(fallbackProp)
        Assert.Equal(typeof<PatrolFallbackState>, fallbackProp.PropertyType)

        // ActorPresenter.FormatPatrolStatusSuffix handles FallingBack and preserves Routing
        let formatSuffix = presenterType.GetMethod("FormatPatrolStatusSuffix", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSuffix)

        let baseSnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let fallingBackMember =
            { baseSnap.Patrol.[0] with
                Posture = PatrolPostureKind.FallingBack
                HasMoveTarget = true
                MoveTarget = Ai.NorthernFarmsteadFallbackRallyPoints.[0] }
        let routingMember = { baseSnap.Patrol.[0] with Posture = PatrolPostureKind.Routing }

        Assert.Equal(" [FALLBACK]", formatSuffix.Invoke(null, [| box fallingBackMember |]) :?> string)
        Assert.Equal(" [ROUTING]", formatSuffix.Invoke(null, [| box routingMember |]) :?> string)

        // TacticalHud.FormatPatrolStatusText displays [FALLBACK] during FallingBack and [CLEARED] on full wipe
        let formatStatusText = hudType.GetMethod("FormatPatrolStatusText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatStatusText)

        let fallbackSnap =
            SimulationSnapshotDto(
                10.0f,
                baseSnap.Soldiers,
                [| fallingBackMember |],
                false,
                MissionOutcomeKind.InProgress,
                baseSnap.PatrolRetreatExit,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                baseSnap.Drone,
                baseSnap.Weather,
                baseSnap.EffectiveSightRange,
                baseSnap.Roe,
                PatrolGoalKind.Bivouac,
                baseSnap.HasCampfire,
                baseSnap.CampfirePosition,
                PatrolFallbackState.FallingBack)
        let fallbackStatus = formatStatusText.Invoke(null, [| box fallbackSnap |]) :?> string
        Assert.Contains("[FALLBACK]", fallbackStatus)
        Assert.DoesNotContain("[CLEARED]", fallbackStatus)

        let clearedSnap =
            SimulationSnapshotDto(
                20.0f,
                baseSnap.Soldiers,
                [| { baseSnap.Patrol.[0] with Hp = 0 } |],
                true,
                MissionOutcomeKind.InProgress,
                baseSnap.PatrolRetreatExit,
                true,
                baseSnap.Soldiers.[0].Position,
                2,
                Array.empty,
                Array.empty,
                baseSnap.Drone,
                baseSnap.Weather,
                baseSnap.EffectiveSightRange,
                baseSnap.Roe,
                PatrolGoalKind.Bivouac,
                baseSnap.HasCampfire,
                baseSnap.CampfirePosition,
                PatrolFallbackState.Regrouped)
        let clearedStatus = formatStatusText.Invoke(null, [| box clearedSnap |]) :?> string
        Assert.Contains("[CLEARED]", clearedStatus)
        Assert.DoesNotContain("[ROUTED]", clearedStatus)

        // SpatialSensorService.TryResolvePatrolNavTarget steers FallingBack survivor to assigned MoveTarget
        let tryResolveNav = sensorType.GetMethod("TryResolvePatrolNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(tryResolveNav)
        let navArgs : obj[] = [| box fallbackSnap; box Array.empty<SightlineEntryDto>; box fallingBackMember; box 18.0f; box Vec3.zero |]
        let resolved = tryResolveNav.Invoke(null, navArgs) :?> bool
        let resolvedPos = navArgs.[4] :?> Vec3
        Assert.True(resolved)
        Assert.Equal(fallingBackMember.MoveTarget, resolvedPos)
    finally
        loadCtx.Unload()
