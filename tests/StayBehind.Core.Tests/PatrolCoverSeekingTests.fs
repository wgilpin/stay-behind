module StayBehind.Core.Tests.PatrolCoverSeekingTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private createTacticalScenario
    (goal: PatrolGoalKind)
    (soldiers: SoldierSpawnDto[])
    (patrol: PatrolAiSpawnDto[])
    (roe: SquadRoe)
    (seed: uint32)
    : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = roe
            PatrolGoal = goal
            HasCampfire = (goal = PatrolGoalKind.Bivouac)
            WaypointDwellSeconds = 2.5f
            WeaponDamage = 20
            PatrolWeaponDamage = 5
            PatrolHp = 100
            WeaponCooldownSeconds = 0.8f
            SoldierWeaponCooldownSeconds = 0.5f
            Seed = seed
            Soldiers = soldiers
            Patrol = patrol }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``Alerted_patrol_scrambles_to_NearbyCover_aligned_against_KnownThreatPosition_and_snaps_on_arrival`` () =
    // 1. Alerted tactical patrol member without AdjacentCover scrambles to aligned NearbyCover within 8.0m,
    //    rejecting unaligned (dot <= 0.35) or out-of-range (> 8.0m) NearbyCover, snaps on arrival, and engages from cover.
    let state0 =
        createTacticalScenario
            PatrolGoalKind.VillageSweep
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 10.0f } |]
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -4.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f 4.0f; Vec3.create 0.0f 0.0f -4.0f |] } |]
            SquadRoe.WeaponsHold
            1101u

    let alertedPatrol =
        state0.Patrol
        |> Map.change (ActorId "patrol-1") (Option.map (fun p ->
            { p with
                Awareness = 1.0f
                Posture = Engaging
                KnownThreatPosition = Some(Vec3.create 0.0f 0.0f 10.0f)
                Facing = Vec3.create 0.0f 0.0f 1.0f }))
    let alertedState = { state0 with Patrol = alertedPatrol }

    // Unaligned NearbyCover (normal points North away from South threat) must be ignored
    let unalignedCoverSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f } |],
            Array.empty,
            [| { ActorId = "patrol-1"
                 Position = Vec3.create 3.0f 0.0f -4.0f
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f -1.0f } |])
    let unalignedStep = Interop.Step alertedState 0.25f Array.empty unalignedCoverSensors
    let p1Unaligned = unalignedStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.False(p1Unaligned.HasMoveTarget)
    Assert.Equal(CoverGrade.None, p1Unaligned.CoverGrade)

    // Out-of-range NearbyCover (> 8.0m) must also be ignored
    let farCoverSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f } |],
            Array.empty,
            [| { ActorId = "patrol-1"
                 Position = Vec3.create 8.5f 0.0f -4.0f
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f 1.0f } |])
    let farStep = Interop.Step alertedState 0.25f Array.empty farCoverSensors
    let p1Far = farStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.False(p1Far.HasMoveTarget)

    // Aligned NearbyCover within 8.0m (4.5m East of patrol-1, Normal pointing South toward soldier-1)
    let coverPos = Vec3.create 4.5f 0.0f -4.0f
    let coverNormal = Vec3.normalize (Vec3.create 0.1f 0.0f 0.99f)
    let steerEast = Vec3.create 1.0f 0.0f 0.0f
    let scrambleSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-1"; Steer = steerEast } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f } |],
            Array.empty,
            [| { ActorId = "patrol-1"
                 Position = coverPos
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick1 = Interop.Step alertedState 0.5f Array.empty scrambleSensors
    let p1Tick1 = tick1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Tick1.HasMoveTarget, "Expected patrol-1 to set HasMoveTarget=true while scrambling to NearbyCover")
    Assert.Equal(coverPos, p1Tick1.MoveTarget)
    Assert.True(p1Tick1.Position.X > 1.5f, $"Expected patrol-1 to advance East along NavSteer, X={p1Tick1.Position.X}")
    Assert.Equal(PatrolPostureKind.Engaging, p1Tick1.Posture)
    Assert.Equal(CoverGrade.None, p1Tick1.CoverGrade)

    // Step second 0.5s tick -> reaches coverPos (4.5m at 4.5m/s = 1.0s) and snaps into directional Cover
    let tick2 = Interop.Step tick1.State 0.5f Array.empty scrambleSensors
    let p1Tick2 = tick2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(0.0f, Vec3.distance coverPos p1Tick2.Position, 3)
    Assert.False(p1Tick2.HasMoveTarget, "Expected MoveTarget cleared on cover arrival")
    Assert.Equal(CoverGrade.Partial, p1Tick2.CoverGrade)
    Assert.Equal(coverNormal, p1Tick2.CoverNormal)
    Assert.Equal(PatrolPostureKind.Engaging, p1Tick2.Posture)

    // Subsequent tick in cover (now with AdjacentCover aligned at coverPos) engages soldier-1 from directional cover
    let settledSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-1"; Steer = steerEast } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.7f } |],
            [| { ActorId = "patrol-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |],
            [| { ActorId = "patrol-1"
                 Position = coverPos
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])
    let engageTick = Interop.Step tick2.State 0.85f Array.empty settledSensors
    Assert.Contains(
        engageTick.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-1" && e.TargetId = "soldier-1")

    // 2. Shocked patrol member holds still during initial ~0.35s flinch, then scrambles to NearbyCover
    //    during remainder of shock window while still holding fire until ShockRemainingSeconds == 0.0
    let ambushBase =
        createTacticalScenario
            PatrolGoalKind.Bivouac
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 10.0f } |]
            [| { Id = "patrol-4"
                 Position = Vec3.create 0.0f 0.0f -4.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f -10.0f; Vec3.create 0.0f 0.0f -4.0f |] } |]
            SquadRoe.WeaponsHold
            1102u
    let ambushSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-4"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f }
               { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f } |])
    let ambushVolley =
        Interop.Step
            ambushBase
            0.1f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-4") |]
            ambushSensors
    let p4Ambush = ambushVolley.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.True(p4Ambush.ShockRemainingSeconds >= 0.6f)

    let shockCoverPos = Vec3.create 4.0f 0.0f -4.0f
    let shockCoverSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-4"; Steer = Vec3.create 1.0f 0.0f 0.0f } |],
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.0f } |],
            Array.empty,
            [| { ActorId = "patrol-4"
                 Position = shockCoverPos
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f 1.0f } |])

    // During initial 0.2s (< 0.35s flinch), patrol-4 stays frozen in flinch
    let flinchStep = Interop.Step ambushVolley.State 0.2f Array.empty shockCoverSensors
    let p4Flinch = flinchStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.Equal(0.0f, p4Flinch.Position.X, 4)
    Assert.False(p4Flinch.HasMoveTarget)
    Assert.DoesNotContain(flinchStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-4")

    // After flinch clears (+0.2s -> 0.4s elapsed > 0.35s) while ShockRemainingSeconds > 0, patrol-4 scrambles to cover
    // without firing until shock reaches 0.0
    let postFlinchStep1 = Interop.Step flinchStep.State 0.2f Array.empty shockCoverSensors
    let postFlinchStep2 = Interop.Step postFlinchStep1.State 0.2f Array.empty shockCoverSensors
    let p4Scrambling = postFlinchStep2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.True(p4Scrambling.ShockRemainingSeconds > 0.0f, "Expected patrol-4 still within shock window")
    Assert.True(p4Scrambling.Position.X > 0.5f, $"Expected post-flinch scramble to move toward cover, X={p4Scrambling.Position.X}")
    Assert.DoesNotContain(postFlinchStep2.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-4")

[<Fact>]
let ``NearbyCover_assigns_distinct_non_overlapping_standpoints_across_patrol_members`` () =
    Assert.Equal(1.2f, Ai.NearbyCoverMinSeparation, 4)

    let threatPos = Vec3.create 0.0f 0.0f 10.0f
    let southNormal = Vec3.create 0.0f 0.0f 1.0f
    // Wall/hedgerow candidates along Z = -6.0 (some only 0.6m apart, others >= 1.2m apart)
    let wallCandidates : NearbyCoverCandidate[] =
        [| { Position = Vec3.create 0.0f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal }
           { Position = Vec3.create 0.6f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal }
           { Position = Vec3.create 1.3f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal }
           { Position = Vec3.create 2.6f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal } |]

    let requests : CoverAssignmentRequest[] =
        [| { ActorId = "patrol-1"
             ActorPosition = Vec3.create 0.1f 0.0f -9.0f
             ThreatPosition = threatPos
             HasPreferredPosition = false
             PreferredPosition = Vec3.zero
             Candidates = wallCandidates }
           { ActorId = "patrol-2"
             ActorPosition = Vec3.create 0.2f 0.0f -9.0f
             ThreatPosition = threatPos
             HasPreferredPosition = false
             PreferredPosition = Vec3.zero
             Candidates = wallCandidates }
           { ActorId = "patrol-3"
             ActorPosition = Vec3.create 0.3f 0.0f -9.0f
             ThreatPosition = threatPos
             HasPreferredPosition = false
             PreferredPosition = Vec3.zero
             Candidates = wallCandidates } |]

    let assignments = Ai.assignNonOverlappingNearbyCover Ai.NearbyCoverMinSeparation requests
    Assert.Equal(3, assignments.Length)

    for i in 0 .. assignments.Length - 1 do
        for j in i + 1 .. assignments.Length - 1 do
            let sepXZ =
                Vec3.distance
                    (Vec3.flattenXZ assignments.[i].Position)
                    (Vec3.flattenXZ assignments.[j].Position)
            Assert.True(
                sepXZ >= Ai.NearbyCoverMinSeparation - 1e-4f,
                $"Expected >= 1.2m separation between {assignments.[i].ActorId} and {assignments.[j].ActorId}, got {sepXZ:F3}m")

    // Reserved ally standpoint prevents a newcomer from stacking within 1.2m of already-covered ally
    let reserved = [| Vec3.create 0.0f 0.0f -6.0f |]
    let singleReq =
        [| { ActorId = "patrol-4"
             ActorPosition = Vec3.create 0.0f 0.0f -9.0f
             ThreatPosition = threatPos
             HasPreferredPosition = false
             PreferredPosition = Vec3.zero
             Candidates =
                [| { Position = Vec3.create 0.0f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal }
                   { Position = Vec3.create 0.8f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal }
                   { Position = Vec3.create 1.5f 0.0f -6.0f; Grade = CoverGrade.Partial; Normal = southNormal } |] } |]
    let afterReserved = Ai.assignNonOverlappingNearbyCoverWithReserved Ai.NearbyCoverMinSeparation reserved singleReq
    let p4Assigned = Assert.Single(afterReserved)
    Assert.True(Vec3.distance (Vec3.flattenXZ p4Assigned.Position) (Vec3.flattenXZ reserved.[0]) >= 1.2f - 1e-4f)

    // When only 1 isolated slot exists for 2 seekers, only 1 receives it (no stacking)
    let isolatedSlot = [| { Position = Vec3.create 0.0f 0.0f -6.0f; Grade = CoverGrade.High; Normal = southNormal } |]
    let twoSeekersOneSlot =
        [| { requests.[0] with Candidates = isolatedSlot }
           { requests.[1] with Candidates = isolatedSlot } |]
    let singleAssigned = Ai.assignNonOverlappingNearbyCover Ai.NearbyCoverMinSeparation twoSeekersOneSlot
    Assert.Single(singleAssigned) |> ignore

    // Hysteresis keeps already-chosen PreferredPosition when another valid slot is slightly closer
    let prefReq =
        [| { ActorId = "patrol-1"
             ActorPosition = Vec3.create 0.4f 0.0f -8.0f
             ThreatPosition = threatPos
             HasPreferredPosition = true
             PreferredPosition = Vec3.create 1.3f 0.0f -6.0f
             Candidates = wallCandidates } |]
    let prefResult = Assert.Single(Ai.assignNonOverlappingNearbyCover Ai.NearbyCoverMinSeparation prefReq)
    Assert.Equal(Vec3.create 1.3f 0.0f -6.0f, prefResult.Position)

    // Step simulation with the 3 assigned standpoints and verify all 3 arrive at distinct >= 1.2m cover slots
    let state0 =
        createTacticalScenario
            PatrolGoalKind.Bivouac
            [| { Id = "soldier-1"; Position = threatPos } |]
            [| { Id = "patrol-1"; Position = Vec3.create 0.1f 0.0f -9.0f; Waypoints = [| Vec3.create 0.1f 0.0f -12.0f |] }
               { Id = "patrol-2"; Position = Vec3.create 0.2f 0.0f -9.0f; Waypoints = [| Vec3.create 0.2f 0.0f -12.0f |] }
               { Id = "patrol-3"; Position = Vec3.create 0.3f 0.0f -9.0f; Waypoints = [| Vec3.create 0.3f 0.0f -12.0f |] } |]
            SquadRoe.WeaponsHold
            1201u
    let alertedMap =
        state0.Patrol
        |> Map.map (fun _ p ->
            { p with
                Awareness = 1.0f
                Posture = Engaging
                KnownThreatPosition = Some threatPos })
    let mutable simState = { state0 with Patrol = alertedMap }
    let nearbyDtos : NearbyCoverEntryDto[] =
        assignments
        |> Array.map (fun a ->
            { NearbyCoverEntryDto.ActorId = a.ActorId
              Position = a.Position
              Grade = a.Grade
              Normal = a.Normal })

    for _ in 1 .. 6 do
        let snap = Interop.ToSnapshot simState
        let steers =
            [| for p in snap.Patrol do
                   let target = assignments |> Array.find (fun a -> a.ActorId = p.Id)
                   let delta = Vec3.flattenXZ (Vec3.sub target.Position p.Position)
                   if Vec3.lengthSq delta > 1e-6f then
                       yield { ActorId = p.Id; Steer = Vec3.normalize delta } |]
        let res = Interop.Step simState 0.25f Array.empty (SensorSnapshotDto(steers, Array.empty, Array.empty, nearbyDtos))
        simState <- res.State

    let finalPatrol = (Interop.ToSnapshot simState).Patrol
    for p in finalPatrol do
        Assert.Equal(CoverGrade.Partial, p.CoverGrade)
        Assert.False(p.HasMoveTarget)
    for i in 0 .. finalPatrol.Length - 1 do
        for j in i + 1 .. finalPatrol.Length - 1 do
            let sep = Vec3.distance (Vec3.flattenXZ finalPatrol.[i].Position) (Vec3.flattenXZ finalPatrol.[j].Position)
            Assert.True(sep >= 1.2f - 1e-4f, $"Expected final patrol separation >= 1.2m, got {sep:F3}m")

[<Fact>]
let ``Open_ground_patrol_without_NearbyCover_drops_to_Kneeling_with_ranged_partial_cover_floor`` () =
    let soldierPos = Vec3.create 0.0f 0.0f 0.0f
    let patrolPos = Vec3.create 0.0f 0.0f -12.0f

    // 1. Engaging tactical patrol within weapon range in open ground (no AdjacentCover, no NearbyCover) adopts Kneeling
    let tacticalState0 =
        createTacticalScenario
            PatrolGoalKind.VillageSweep
            [| { Id = "soldier-1"; Position = soldierPos } |]
            [| { Id = "patrol-1"
                 Position = patrolPos
                 Waypoints = [| Vec3.create 0.0f 0.0f 0.0f; patrolPos |] } |]
            SquadRoe.WeaponsHold
            1301u
    let alertedTactical =
        { tacticalState0 with
            Patrol =
                tacticalState0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun p ->
                    { p with
                        Awareness = 1.0f
                        Facing = Vec3.create 0.0f 0.0f 1.0f
                        KnownThreatPosition = Some soldierPos })) }
    let openSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f } |])
    let openStep = Interop.Step alertedTactical 0.25f Array.empty openSensors
    let p1Open = openStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, p1Open.Posture)
    Assert.Equal(SoldierStance.Kneeling, p1Open.Stance)
    Assert.Equal(CoverGrade.None, p1Open.CoverGrade)
    Assert.False(p1Open.HasMoveTarget)

    // 2. Hit probability math: Standing preserves exact 0.80 - 0.20 * rangeRatio; Kneeling open ground (>= 4.0m) applies reduction
    let expectedStanding12m = 0.80f - 0.20f * (12.0f / 22.0f)
    let standingProb =
        Combat.shotHitProbabilityForStance soldierPos patrolPos None CoverGrade.None SoldierStance.Standing 12.0f 22.0f 1.0f
    let kneelingProb =
        Combat.shotHitProbabilityForStance soldierPos patrolPos None CoverGrade.None SoldierStance.Kneeling 12.0f 22.0f 1.0f
    let kneelingCloseProb =
        Combat.shotHitProbabilityForStance soldierPos (Vec3.create 0.0f 0.0f -3.0f) None CoverGrade.None SoldierStance.Kneeling 3.0f 22.0f 1.0f
    let standingCloseProb =
        Combat.shotHitProbabilityForStance soldierPos (Vec3.create 0.0f 0.0f -3.0f) None CoverGrade.None SoldierStance.Standing 3.0f 22.0f 1.0f

    Assert.Equal(expectedStanding12m, standingProb, 5)
    Assert.True(kneelingProb < standingProb, $"Expected Kneeling open prob ({kneelingProb}) < Standing ({standingProb})")
    Assert.Equal(expectedStanding12m * 0.75f, kneelingProb, 5)
    Assert.Equal(standingCloseProb, kneelingCloseProb, 5)
    Assert.Equal(CoverGrade.None, Combat.effectiveCoverGradeForStance soldierPos patrolPos None CoverGrade.None SoldierStance.Kneeling 12.0f)

    // 3. End-to-end Interop.Step burst: kneeling open-ground tactical patrol takes fewer hits than standing legacy patrol
    let runSquadBurst (goal: PatrolGoalKind) =
        let baseCfg = Interop.DefaultSlice1Config()
        let cfg : Slice1ScenarioConfigDto =
            { baseCfg with
                StartCarryingBergens = false
                DroneOperatorId = ""
                InitialRoe = SquadRoe.WeaponsFree
                PatrolGoal = goal
                HasCampfire = (goal = PatrolGoalKind.Bivouac)
                WeaponDamage = 1
                PatrolWeaponDamage = 0
                PatrolHp = 100
                WeaponCooldownSeconds = 999.0f
                SoldierWeaponCooldownSeconds = 0.25f
                Seed = 1302u
                Soldiers = [| { Id = "soldier-1"; Position = soldierPos } |]
                Patrol = [| { Id = "patrol-1"; Position = patrolPos; Waypoints = Array.empty } |] }
        let s0 = Interop.CreateSlice1Scenario cfg
        let mutable st =
            { s0 with
                Patrol =
                    s0.Patrol
                    |> Map.change (ActorId "patrol-1") (Option.map (fun p ->
                        { p with
                            Awareness = 1.0f
                            Facing = Vec3.create 0.0f 0.0f 1.0f
                            KnownThreatPosition = Some soldierPos })) }
        let mutable hits = 0
        for _ in 1 .. 40 do
            let res = Interop.Step st 0.3f Array.empty openSensors
            st <- res.State
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-1" && ev.Hit then
                    hits <- hits + 1
        st, hits

    let legacyAfter, standingHits = runSquadBurst PatrolGoalKind.WaypointPatrol
    let tacticalAfter, kneelingHits = runSquadBurst PatrolGoalKind.VillageSweep
    let legacyP1 = (Interop.ToSnapshot legacyAfter).Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let tacticalP1 = (Interop.ToSnapshot tacticalAfter).Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(SoldierStance.Standing, legacyP1.Stance)
    Assert.Equal(SoldierStance.Kneeling, tacticalP1.Stance)
    Assert.True(kneelingHits < standingHits, $"Expected kneeling open-ground hits ({kneelingHits}) < standing hits ({standingHits})")

    // 4. ActorPresenter renders Kneeling patrol rig in lowered crouch/cover posture
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCoverSeekingAc3Test", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let resolveAnim = presenterType.GetMethod("ResolveTargetAnimState", BindingFlags.Public ||| BindingFlags.Static)
        let rigOffset = presenterType.GetMethod("ComputeRigOffsetY", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveAnim)
        Assert.NotNull(rigOffset)

        Assert.Equal("cover", resolveAnim.Invoke(null, [| box false; box false; box false; box false; box SoldierStance.Kneeling |]) :?> string)
        Assert.Equal("fire", resolveAnim.Invoke(null, [| box false; box true; box false; box false; box SoldierStance.Kneeling |]) :?> string)
        let crouchFireOffset = rigOffset.Invoke(null, [| box SoldierStance.Kneeling; box "fire" |]) :?> float32
        Assert.True(crouchFireOffset < -0.25f, $"Expected lowered crouch firing rig offset < -0.25, got {crouchFireOffset}")
    finally
        loadCtx.Unload()

[<Fact>]
let ``SpatialSensorService_SampleNearbyCover_and_MoveTarget_nav_steering_are_wired`` () =
    // 1. 1-, 2-, 3-, and 4-argument SensorSnapshotDto constructors remain source- & binary-compatible
    let steerArr = [| { ActorId = "patrol-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |]
    let sightArr =
        [| { ObserverId = "patrol-1"
             TargetId = "soldier-1"
             HasLineOfSight = true
             TargetCover = CoverGrade.None
             Distance = 12.0f } |]
    let adjArr =
        [| { ActorId = "soldier-1"
             Grade = CoverGrade.Partial
             Normal = Vec3.create 0.0f 0.0f -1.0f } |]
    let nearArr : NearbyCoverEntryDto[] =
        [| { ActorId = "patrol-1"
             Position = Vec3.create 3.0f 0.0f -4.0f
             Grade = CoverGrade.Partial
             Normal = Vec3.create 0.0f 0.0f 1.0f } |]

    let dto1 = SensorSnapshotDto(steerArr)
    let dto2 = SensorSnapshotDto(steerArr, sightArr)
    let dto3 = SensorSnapshotDto(steerArr, sightArr, adjArr)
    let dto4 = SensorSnapshotDto(steerArr, sightArr, adjArr, nearArr)

    Assert.Empty(dto1.NearbyCover)
    Assert.Empty(dto2.NearbyCover)
    Assert.Empty(dto3.NearbyCover)
    Assert.Single(dto4.NearbyCover) |> ignore

    // Passing null for 4th arg defaults safely to empty array
    let dtoNull = SensorSnapshotDto(steerArr, sightArr, adjArr, null)
    Assert.Empty(dtoNull.NearbyCover)

    // 2. SpatialSensorService.cs wires SampleNearbyCover, 4-arg SensorSnapshotDto, and MoveTarget nav steering
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let sensorText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))

    Assert.Contains("SampleNearbyCover", sensorText)
    Assert.Contains("NearbyCoverEntryDto", sensorText)
    Assert.Contains("assignNonOverlappingNearbyCover", sensorText)
    Assert.Contains("TryResolvePatrolNavTarget", sensorText)
    Assert.Contains("new SensorSnapshotDto(navEntries, sightlineEntries, coverEntries, nearbyCoverEntries)", sensorText)

    // 3. Reflection against compiled StayBehind.dll verifies SampleNearbyCover and unified MoveTarget steering
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCoverSeekingAc4Test", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)

        let sampleNearbyMethod =
            sensorType.GetMethod(
                "SampleNearbyCover",
                BindingFlags.Public ||| BindingFlags.Instance,
                null,
                [| typeof<SimulationSnapshotDto> |],
                null)
        Assert.NotNull(sampleNearbyMethod)

        let resolveNavMethod =
            sensorType.GetMethod("TryResolvePatrolNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveNavMethod)

        let state0 = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac))
        let snap0 = Interop.ToSnapshot state0
        let basePatrol = snap0.Patrol.[0]
        let coverDest = Vec3.create 5.0f 0.0f -12.0f

        // Tactical goal with HasMoveTarget = true (even while within WeaponRange & post-flinch shock) steers to MoveTarget
        let scramblingPatrol =
            { basePatrol with
                Posture = PatrolPostureKind.Engaging
                Awareness = 1.0f
                ShockRemainingSeconds = 0.45f
                HasMoveTarget = true
                MoveTarget = coverDest }
        let argsScramble : obj[] = [| box snap0; box sightArr; box scramblingPatrol; box 22.0f; box Vec3.zero |]
        let shouldSteerScramble = resolveNavMethod.Invoke(null, argsScramble) :?> bool
        Assert.True(shouldSteerScramble, "Expected tactical patrol with HasMoveTarget=true to steer to MoveTarget")
        Assert.Equal(coverDest, argsScramble.[4] :?> Vec3)

        // Tactical goal with HasMoveTarget = false (settled in cover / kneeling / flinch freeze) does not steer
        let settledPatrol = { scramblingPatrol with HasMoveTarget = false; MoveTarget = Vec3.zero }
        let argsSettled : obj[] = [| box snap0; box sightArr; box settledPatrol; box 22.0f; box Vec3.zero |]
        let shouldSteerSettled = resolveNavMethod.Invoke(null, argsSettled) :?> bool
        Assert.False(shouldSteerSettled, "Expected tactical patrol with HasMoveTarget=false not to emit NavSteer")

        // Routing always steers to PatrolRetreatExit
        let routingPatrol = { settledPatrol with Posture = PatrolPostureKind.Routing }
        let argsRouting : obj[] = [| box snap0; box sightArr; box routingPatrol; box 22.0f; box Vec3.zero |]
        let shouldSteerRouting = resolveNavMethod.Invoke(null, argsRouting) :?> bool
        Assert.True(shouldSteerRouting)
        Assert.Equal(snap0.PatrolRetreatExit, argsRouting.[4] :?> Vec3)
    finally
        loadCtx.Unload()
