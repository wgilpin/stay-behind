module StayBehind.Core.Tests.QrfWaveSpawningTests

open System
open System.IO
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private woodlandEntrance : BaseEntranceZone =
    { Center = Vec3.create 0.0f 0.0f 24.0f
      Radius = 4.5f
      IsWoodland = true }

let private makeWoodlandWaveRaid (parishAlert: int) (anchors: Vec3 list) : SimulationState =
    let baseOp = { Operation.createNewWithSeed 4242u with ParishAlert = parishAlert }
    let mapDef : RaidMapDefinition =
        { SiteId = "farmstead"
          Bounds = MapBounds.create -30.0f 30.0f -90.0f 30.0f
          BaseEntrance = woodlandEntrance
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -2.0f 0.0f 12.0f }
              { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 0.0f 0.0f 12.0f }
              { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create 2.0f 0.0f 12.0f } ]
          BivouacPatrolSpawns =
            [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create -4.0f 0.0f -60.0f; Waypoints = [ Vec3.create -4.0f 0.0f -60.0f ] }
              { Id = ActorId "patrol-2"; SpawnPosition = Vec3.create 0.0f 0.0f -60.0f; Waypoints = [ Vec3.create 0.0f 0.0f -60.0f ] }
              { Id = ActorId "patrol-3"; SpawnPosition = Vec3.create 4.0f 0.0f -60.0f; Waypoints = [ Vec3.create 4.0f 0.0f -60.0f ] }
              { Id = ActorId "patrol-4"; SpawnPosition = Vec3.create -8.0f 0.0f -62.0f; Waypoints = [ Vec3.create -8.0f 0.0f -62.0f ] }
              { Id = ActorId "patrol-5"; SpawnPosition = Vec3.create 8.0f 0.0f -62.0f; Waypoints = [ Vec3.create 8.0f 0.0f -62.0f ] }
              { Id = ActorId "patrol-6"; SpawnPosition = Vec3.create 0.0f 0.0f -66.0f; Waypoints = [ Vec3.create 0.0f 0.0f -66.0f ] } ]
          SweepPatrolSpawns = []
          ReinforcementSpawns = []
          CampfirePosition = Some(Vec3.create 0.0f 0.0f -60.0f)
          QrfEntryAnchors = anchors
          GarrisonQrfAnchor = None
          RetreatExits = [ Vec3.create 0.0f 0.0f -85.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures = Map.empty }
    Operation.beginRaidWithMap baseOp mapDef

let private buildFullSightlines (snap: SimulationSnapshotDto) =
    [| for s in snap.Soldiers do
           if s.Hp > 0 then
               for p in snap.Patrol do
                   if p.Hp > 0 && p.Posture <> PatrolPostureKind.EscapedOffMap then
                       let d = Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ p.Position)
                       yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d }
                       yield { ObserverId = p.Id; TargetId = s.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d } |]

[<Fact>]
let ``Core_files_stay_under_750_lines_and_QrfWave_module_exposes_Dormant_Countdown_and_WaveActive_transitions`` () =
    let coreDir = Path.Combine(findRepoRoot (), "src", "StayBehind.Core")
    Assert.True(File.Exists(Path.Combine(coreDir, "QrfWave.fs")), "Expected QrfWave.fs in StayBehind.Core")

    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lines.Length}")
        let content = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", content, StringComparison.OrdinalIgnoreCase)

    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

    let raid = makeWoodlandWaveRaid 0 [ Vec3.create -14.0f 0.0f -70.0f ]
    Assert.Equal(Dormant, raid.QrfWaveState)
    Assert.Equal(0, raid.QrfWaveCount)
    Assert.Equal(QrfPhaseKind.Dormant, (Interop.ToSnapshot raid).QrfPhase)

    let alerted =
        { raid with
            Patrol =
                raid.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m -> { m with Awareness = 1.0f; Posture = Engaging })) }
    let mutable curCountdown = alerted
    let countdownEvents = ResizeArray<SimEventDto>()
    for _ in 1 .. 20 do
        if curCountdown.QrfWaveState = Dormant then
            let s = Interop.Step curCountdown 0.25f Array.empty (SensorSnapshotDto(Array.empty))
            countdownEvents.AddRange(s.Events)
            curCountdown <- s.State
    Assert.Contains(countdownEvents, fun e -> e.Kind = SimEventKind.RadioCallStarted)
    Assert.Contains(countdownEvents, fun e -> e.Kind = SimEventKind.QrfTriggered)
    let countdownSnap = Interop.ToSnapshot curCountdown
    match curCountdown.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 119.5f, 120.5f)
    | other -> Assert.Fail($"Expected Countdown, got {other}")
    Assert.Equal(QrfPhaseKind.Countdown, countdownSnap.QrfPhase)
    Assert.False(countdownSnap.IsQrfWaveActive)

    let nearZero =
        { curCountdown with
            QrfWaveState = Countdown 0.2f
            QrfRemainingSeconds = Some 0.2f }
    let wave1Step = Interop.Step nearZero 0.3f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(InProgress, wave1Step.State.Outcome)
    Assert.Empty(wave1Step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))
    Assert.Equal(1, wave1Step.State.QrfWaveCount)
    Assert.Equal(QrfPhaseKind.WaveActive, wave1Step.Snapshot.QrfPhase)
    Assert.True(wave1Step.Snapshot.IsQrfWaveActive)
    match wave1Step.State.QrfWaveState with
    | WaveActive(1, nextSec) -> Assert.InRange(nextSec, 45.0f, 60.0f)
    | other -> Assert.Fail($"Expected WaveActive(1, ...), got {other}")

[<Fact>]
let ``Woodland_raid_at_zero_spawns_Qrf_wave_instead_of_ScatteredByQrf_and_escalates_follow_up_waves_up_to_enemy_cap`` () =
    let northAnchor = Vec3.create -12.0f 0.0f -76.0f
    let corridorAnchor = Vec3.create 14.0f 0.0f -20.0f

    let lowAlertNearZero =
        { makeWoodlandWaveRaid 0 [ northAnchor; corridorAnchor ] with
            QrfWaveState = Countdown 0.2f
            QrfRemainingSeconds = Some 0.2f }
    let wave1Low = Interop.Step lowAlertNearZero 0.3f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(InProgress, wave1Low.State.Outcome)
    Assert.Empty(wave1Low.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))
    match wave1Low.State.QrfWaveState with
    | WaveActive(1, nextSec) -> Assert.InRange(nextSec, 59.5f, 60.5f)
    | other -> Assert.Fail($"Expected WaveActive(1, ~60), got {other}")

    let w1Members =
        wave1Low.State.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
        |> List.map snd
    Assert.InRange(w1Members.Length, 3, 4)
    for m in w1Members do
        Assert.True(m.IsQrfMember)
        Assert.Equal(1.0f, m.Awareness)
        Assert.True(m.Hp > 0)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ northAnchor) <= 3.0f)

    // Distinct staggered offsets around the entry anchor
    let distinctPositions = w1Members |> List.map (fun m -> m.Position) |> List.distinct
    Assert.Equal(w1Members.Length, distinctPositions.Length)

    // DTO mirrors IsQrfMember and SimEventKind.QrfWaveSpawned
    let w1Dtos =
        wave1Low.Snapshot.Patrol
        |> Array.filter (fun p -> p.Id.StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
    Assert.Equal(w1Members.Length, w1Dtos.Length)
    Assert.All(w1Dtos, fun p -> Assert.True(p.IsQrfMember))

    let spawnedEvents = wave1Low.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfWaveSpawned)
    Assert.Single(spawnedEvents) |> ignore
    Assert.Equal(1, spawnedEvents.[0].Damage)
    Assert.Equal(w1Members.Length, spawnedEvents.[0].RemainingHp)
    Assert.Equal(northAnchor, spawnedEvents.[0].Position)

    // High ParishAlert scales nextWaveSeconds toward 45s and escalates follow-up waves up to <= 14 living active enemies
    let highAlertNearZero =
        { makeWoodlandWaveRaid 100 [ northAnchor; corridorAnchor ] with
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let mutable state = (Interop.Step highAlertNearZero 0.2f Array.empty (SensorSnapshotDto(Array.empty))).State
    match state.QrfWaveState with
    | WaveActive(1, nextSec) -> Assert.InRange(nextSec, 44.5f, 45.5f)
    | other -> Assert.Fail($"Expected WaveActive(1, ~45), got {other}")

    // Trigger Wave 2, Wave 3, Wave 4
    for expectedMaxWave in [ 2; 3; 4 ] do
        let currRem =
            match state.QrfWaveState with
            | WaveActive(_, rem) -> rem
            | _ -> failwith "Expected WaveActive"
        let ready =
            { state with
                QrfWaveState = WaveActive(state.QrfWaveCount, 0.1f)
                QrfRemainingSeconds = Some 0.1f }
        let step = Interop.Step ready 0.2f Array.empty (SensorSnapshotDto(Array.empty))
        state <- step.State
        let livingActiveCount =
            state.Patrol
            |> Map.toSeq
            |> Seq.sumBy (fun (_, m) -> if m.Hp > 0 && m.Posture <> EscapedOffMap then 1 else 0)
        Assert.True(livingActiveCount <= 14, $"Expected <= 14 living active enemies, got {livingActiveCount}")
        Assert.True(currRem > 0.0f)
        Assert.True(state.QrfWaveCount <= expectedMaxWave)

    // Wave 2 used the corridor anchor
    let w2Members =
        state.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w2-", StringComparison.Ordinal))
        |> List.map snd
    Assert.NotEmpty(w2Members)
    Assert.True(Vec3.distance (Vec3.flattenXZ w2Members.Head.Position) (Vec3.flattenXZ corridorAnchor) <= 3.0f)

[<Fact>]
let ``Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure`` () =
    // Spawn Wave 1 with 6 initial garrison members and 3 QRF members
    let raid0 =
        { makeWoodlandWaveRaid 0 [ Vec3.create 0.0f 0.0f -30.0f ] with
            Soldiers =
                makeWoodlandWaveRaid 0 []
                |> fun s -> s.Soldiers |> Map.map (fun _ sol -> { sol with Hp = 500; Position = Vec3.create 0.0f 0.0f 24.0f })
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let wave1Res = Interop.Step raid0 0.2f Array.empty (SensorSnapshotDto(Array.empty))
    let mutable state =
        { wave1Res.State with
            Patrol =
                wave1Res.State.Patrol
                |> Map.map (fun _ m ->
                    if not m.IsQrfMember then { m with Awareness = 1.0f; Posture = Engaging } else m) }
    Assert.Equal(6, state.InitialPatrolCount)

    // Down all 3 Wave 1 QRF members first -> must NOT trigger garrison RunningOffMap or skew InitialPatrolCount
    let qrfIds =
        state.Patrol
        |> Map.toList
        |> List.choose (fun (id, m) -> if m.IsQrfMember then Some id else None)
    state <-
        { state with
            Patrol =
                qrfIds
                |> List.fold (fun acc id -> Map.change id (Option.map (fun m -> { m with Hp = 0 })) acc) state.Patrol }
    let afterQrfLoss = Interop.Step state 0.2f Array.empty (SensorSnapshotDto(Array.empty))
    let p6AfterQrfLoss = afterQrfLoss.State.Patrol.[ActorId "patrol-6"]
    Assert.NotEqual(RunningOffMap, p6AfterQrfLoss.Posture)

    // Now spawn Wave 2 so living QRF members are present alongside garrison
    let wave2Ready =
        { afterQrfLoss.State with
            QrfWaveState = WaveActive(1, 0.1f)
            QrfRemainingSeconds = Some 0.1f }
    let wave2Res = Interop.Step wave2Ready 0.2f Array.empty (SensorSnapshotDto(Array.empty))
    state <- wave2Res.State

    // Down 5 of 6 garrison members -> surviving garrison patrol-6 MUST break into RunningOffMap
    // while Wave 2 QRF members NEVER enter RunningOffMap or Routing
    state <-
        { state with
            Patrol =
                [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4"; "patrol-5" ]
                |> List.fold (fun acc pid -> Map.change (ActorId pid) (Option.map (fun m -> { m with Hp = 0 })) acc) state.Patrol }
    let runnerStep = Interop.Step state 0.2f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(RunningOffMap, runnerStep.State.Patrol.[ActorId "patrol-6"].Posture)
    for (_, m) in Map.toSeq runnerStep.State.Patrol do
        if m.IsQrfMember && m.Hp > 0 then
            Assert.NotEqual(RunningOffMap, m.Posture)
            Assert.NotEqual(Routing, m.Posture)

    // Even if the last garrison member dies/escapes, QRF members NEVER enter Routing
    let noGarrison =
        { runnerStep.State with
            Patrol = Map.change (ActorId "patrol-6") (Option.map (fun m -> { m with Hp = 0 })) runnerStep.State.Patrol }
    let postWipeStep = Interop.Step noGarrison 0.2f Array.empty (SensorSnapshotDto(Array.empty))
    let qrfMemberId, qrfMember =
        postWipeStep.State.Patrol
        |> Map.toList
        |> List.find (fun (_, m) -> m.IsQrfMember && m.Hp > 0)
    Assert.NotEqual(Routing, qrfMember.Posture)
    Assert.NotEqual(RunningOffMap, qrfMember.Posture)

    // Place QRF member with QrfDispatchOrigin at (0, 0, -5) and step with NavSteer toward MoveTarget:
    // sweeps to incident site (0, 0, -5) and holds there (MoveTarget = None) while squad is unspotted;
    // once a squadmate inside BaseEntranceZone is spotted, QrfDispatchOrigin refreshes and QRF clamps at standoff ring (~10.5m).
    let incidentPos = Vec3.create 0.0f 0.0f -5.0f
    let pursuitSetup =
        { postWipeStep.State with
            QrfDispatchOrigin = Some incidentPos
            Patrol =
                postWipeStep.State.Patrol
                |> Map.change qrfMemberId (Option.map (fun m ->
                    { m with
                        Position = Vec3.create 0.0f 0.0f -12.0f
                        KnownThreatPosition = Some incidentPos
                        MoveTarget = Some incidentPos })) }

    let mutable chaseState = pursuitSetup
    for _ in 1 .. 15 do
        let curr = chaseState.Patrol.[qrfMemberId]
        let steers =
            match curr.MoveTarget with
            | Some mt ->
                let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub mt curr.Position))
                [| { ActorId = ActorId.value qrfMemberId; Steer = dir } |]
            | None -> Array.empty
        let step = Interop.Step chaseState 0.5f Array.empty (SensorSnapshotDto(steers))
        chaseState <- step.State

    let heldAtIncident = chaseState.Patrol.[qrfMemberId]
    Assert.True(Vec3.distance (Vec3.flattenXZ heldAtIncident.Position) (Vec3.flattenXZ incidentPos) <= 1.25f)
    Assert.Equal(None, heldAtIncident.MoveTarget)

    // Spotter at (0, 0, 5) facing south sees squadmate inside BaseEntranceZone -> QRF advances to standoff ring (~10.5m)
    let chaseWithSpotter =
        { chaseState with
            Patrol =
                chaseState.Patrol
                |> Map.change qrfMemberId (Option.map (fun m ->
                    { m with
                        Position = Vec3.create 0.0f 0.0f 5.0f
                        Facing = Vec3.create 0.0f 0.0f 1.0f })) }
    let extractSightlines = buildFullSightlines (Interop.ToSnapshot chaseWithSpotter)
    let extractStep =
        Interop.Step chaseWithSpotter 0.25f [| PlayerCommandDto.ExtractSquad() |] (SensorSnapshotDto(Array.empty, extractSightlines))
    Assert.Equal(MissionOutcomeKind.Victory, extractStep.Snapshot.Outcome)
    Assert.True(extractStep.Snapshot.HasBaseExposure)
    Assert.True(extractStep.Snapshot.BaseExposure.AnySquadmateInEnemyLos)
    Assert.True(extractStep.Snapshot.BaseExposure.CompromiseDelta >= 35)

    // Operation.resolveRaid folds +5 * N ParishAlert on top of combat/exposure deltas
    let startOp = { Operation.createNewWithSeed 4242u with ParishAlert = 10 }
    let resolved = Operation.resolveRaid startOp extractStep.State
    let totalCasualties =
        extractStep.State.Patrol
        |> Map.toSeq
        |> Seq.sumBy (fun (_, m) -> if m.Hp <= 0 then 1 else 0)
    let expectedAlert =
        Math.Clamp(10 + 10 + 2 * totalCasualties + 5 * extractStep.State.QrfWaveCount + 10, 0, 100)
    Assert.Equal(expectedAlert, resolved.ParishAlert)
    Assert.True(resolved.HideoutCompromise >= 5 + extractStep.Snapshot.BaseExposure.CompromiseDelta)

[<Fact>]
let ``Legacy_BaseEntrance_None_scenarios_preserve_ScatteredByQrf_and_PlayerCommandKind_stays_at_15`` () =
    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

    let op = { Operation.createNewWithSeed 99u with ParishAlert = 15 }
    let legacyRaid =
        { Operation.beginRaid op with
            QrfRemainingSeconds = Some 0.2f }
    Assert.True(legacyRaid.BaseEntrance.IsNone)
    Assert.Empty(legacyRaid.QrfEntryAnchors)

    let scatterStep = Interop.Step legacyRaid 0.3f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Scattered, scatterStep.Snapshot.Outcome)
    Assert.Contains(scatterStep.Events, fun e -> e.Kind = SimEventKind.SquadScatteredByQrf)
    Assert.Empty(scatterStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfWaveSpawned))
    Assert.Equal(0, scatterStep.State.QrfWaveCount)

    let resolvedLegacy = Operation.resolveRaid op scatterStep.State
    // No wave alert bonus (+0) on legacy ScatteredByQrf
    Assert.Equal(15 + 10 + 15, resolvedLegacy.ParishAlert)

[<Fact>]
let ``Qrf_records_QrfDispatchOrigin_from_radio_or_loud_shot_and_routes_spawned_wave_there`` () =
    let northAnchor = Vec3.create -12.0f 0.0f -76.0f
    let callPos = Vec3.create -4.0f 0.0f -42.0f
    let radioRaid0 = makeWoodlandWaveRaid 0 [ northAnchor ]
    let radioRaid =
        { radioRaid0 with
            Patrol =
                radioRaid0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Position = callPos
                        Awareness = 1.0f
                        Posture = Engaging
                        KnownThreatPosition = Some(Vec3.create 0.0f 0.0f -36.0f)
                        AlarmPhase = TransmittingRadio(callPos, 0.2f) })) }
    let radioStep = Interop.Step radioRaid 0.25f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Contains(radioStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Equal(Some callPos, radioStep.State.QrfDispatchOrigin)

    let radioWaveReady =
        { radioStep.State with
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let radioWaveStep = Interop.Step radioWaveReady 0.25f Array.empty (SensorSnapshotDto(Array.empty))
    let radioQrfMembers =
        radioWaveStep.State.Patrol
        |> Map.toList
        |> List.choose (fun (_, m) -> if m.IsQrfMember then Some m else None)
    Assert.NotEmpty(radioQrfMembers)
    Assert.All(radioQrfMembers, fun m ->
        Assert.Equal(Some callPos, m.KnownThreatPosition)
        Assert.Equal(Some callPos, m.MoveTarget))

    // LoudUnsuppressed soldier shot triggers Countdown with QrfDispatchOrigin = Some shotPos and routes spawned wave there
    let shotPos = Vec3.create 3.0f 0.0f -18.0f
    let shotRaid0 = makeWoodlandWaveRaid 0 [ northAnchor ]
    let shotRaid =
        { shotRaid0 with
            Soldiers =
                shotRaid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = shotPos
                        ActiveWeaponSlot = ActiveWeaponSlot.Primary
                        Loadout = { s.Loadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 } }))
            Patrol =
                shotRaid0.Patrol
                |> Map.map (fun pid m ->
                    if pid = ActorId "patrol-1" then
                        { m with Position = Vec3.create 3.0f 0.0f -30.0f; IsSpotted = true }
                    else
                        m) }
    let sightlines =
        [| { ObserverId = "soldier-1"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 12.0f } |]
    let shotStep = Interop.Step shotRaid 0.25f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (SensorSnapshotDto(Array.empty, sightlines))
    Assert.Contains(shotStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Equal(Some shotPos, shotStep.State.QrfDispatchOrigin)

    let shotWaveReady =
        { shotStep.State with
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let shotWaveStep = Interop.Step shotWaveReady 0.25f Array.empty (SensorSnapshotDto(Array.empty))
    let shotQrfMembers =
        shotWaveStep.State.Patrol
        |> Map.toList
        |> List.choose (fun (_, m) -> if m.IsQrfMember then Some m else None)
    Assert.NotEmpty(shotQrfMembers)
    Assert.All(shotQrfMembers, fun m ->
        Assert.Equal(Some shotPos, m.KnownThreatPosition)
        Assert.Equal(Some shotPos, m.MoveTarget))

[<Fact>]
let ``Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted`` () =
    let northAnchor = Vec3.create -12.0f 0.0f -76.0f
    let incidentPos = Vec3.create 0.0f 0.0f -20.0f
    let raid0 = makeWoodlandWaveRaid 0 [ northAnchor ]
    let raid =
        { raid0 with
            Soldiers = raid0.Soldiers |> Map.map (fun _ s -> { s with Hp = 500 })
            Patrol =
                raid0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Position = incidentPos
                        Awareness = 1.0f
                        Posture = Engaging
                        KnownThreatPosition = Some incidentPos
                        AlarmPhase = TransmittingRadio(incidentPos, 0.2f) })) }
    let triggered = (Interop.Step raid 0.25f Array.empty (SensorSnapshotDto(Array.empty))).State
    Assert.Equal(Some incidentPos, triggered.QrfDispatchOrigin)

    let ready = { triggered with QrfWaveState = Countdown 0.1f; QrfRemainingSeconds = Some 0.1f }
    let mutable cur = (Interop.Step ready 0.2f Array.empty (SensorSnapshotDto(Array.empty))).State
    let w1Ids =
        cur.Patrol
        |> Map.toList
        |> List.choose (fun (id, m) -> if m.IsQrfMember then Some id else None)
    Assert.NotEmpty(w1Ids)

    let steerTowardMoveTarget (st: SimulationState) =
        st.Patrol
        |> Map.toArray
        |> Array.choose (fun (id, m) ->
            if m.IsQrfMember && m.Hp > 0 && m.MoveTarget.IsSome then
                let delta = Vec3.flattenXZ (Vec3.sub m.MoveTarget.Value m.Position)
                if Vec3.lengthSq delta > 1e-6f then Some { ActorId = ActorId.value id; Steer = Vec3.normalize delta } else None
            else
                None)

    // AC-2: Advance past arrival at QrfDispatchOrigin with zero sightlines -> QRF stops and holds at incidentPos
    for _ in 1 .. 60 do
        cur <- (Interop.Step cur 0.25f Array.empty (SensorSnapshotDto(steerTowardMoveTarget cur))).State

    for id in w1Ids do
        let m = cur.Patrol.[id]
        Assert.Equal(None, m.MoveTarget)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ incidentPos) <= 1.25f)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ woodlandEntrance.Center) > 40.0f)

    // AC-3: A living patrol sentry spots soldier-1 at spottedPos (outside BaseEntrance) -> QrfDispatchOrigin updates and QRF advances
    let spottedPos = Vec3.create 14.0f 0.0f 14.0f
    let spotterPos = Vec3.create 12.0f 0.0f 4.0f
    let withSpotter =
        { cur with
            Soldiers =
                cur.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = spottedPos }))
            Patrol =
                cur.Patrol
                |> Map.change (ActorId "patrol-2") (Option.map (fun m ->
                    { m with
                        Position = spotterPos
                        Facing = Vec3.create 0.0f 0.0f 1.0f })) }
    let spotSightlines =
        [| { ObserverId = "patrol-2"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.2f } |]
    let spottedStep = Interop.Step withSpotter 0.25f Array.empty (SensorSnapshotDto(steerTowardMoveTarget withSpotter, spotSightlines))
    Assert.Equal(Some spottedPos, spottedStep.State.QrfDispatchOrigin)
    let advanceStep = Interop.Step spottedStep.State 0.25f Array.empty (SensorSnapshotDto(steerTowardMoveTarget spottedStep.State, spotSightlines))
    for id in w1Ids do
        let beforeDist = Vec3.distance (Vec3.flattenXZ cur.Patrol.[id].Position) (Vec3.flattenXZ spottedPos)
        let afterM = advanceStep.State.Patrol.[id]
        let afterDist = Vec3.distance (Vec3.flattenXZ afterM.Position) (Vec3.flattenXZ spottedPos)
        Assert.Equal(Some spottedPos, afterM.MoveTarget)
        Assert.True(afterDist < beforeDist, $"Expected QRF {id} to advance toward spottedPos ({afterDist:F2} < {beforeDist:F2})")

    // AC-4: Squadmate actively spotted inside BaseEntrance -> clampTargetOutsideStandoff keeps QRF outside standoff ring
    let baseSpotState =
        { advanceStep.State with
            Soldiers =
                spottedStep.State.Soldiers
                |> Map.map (fun _ s -> { s with Position = woodlandEntrance.Center })
            Patrol =
                spottedStep.State.Patrol
                |> Map.change (ActorId "patrol-2") (Option.map (fun m ->
                    { m with
                        Position = Vec3.create 0.0f 0.0f 10.0f
                        Facing = Vec3.create 0.0f 0.0f 1.0f })) }
    let baseSightlines =
        [| { ObserverId = "patrol-2"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 14.0f } |]
    let mutable standoffCur = baseSpotState
    for _ in 1 .. 60 do
        standoffCur <- (Interop.Step standoffCur 0.25f Array.empty (SensorSnapshotDto(steerTowardMoveTarget standoffCur, baseSightlines))).State

    Assert.Equal(Some woodlandEntrance.Center, standoffCur.QrfDispatchOrigin)
    let minStandoff = woodlandEntrance.Radius + QrfPursuer.QrfStandoffExtraMeters
    for id in w1Ids do
        let m = standoffCur.Patrol.[id]
        let distToBase = Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ woodlandEntrance.Center)
        Assert.True(distToBase >= minStandoff - 0.1f, $"Expected QRF {id} outside standoff ring ({minStandoff:F2}m), was {distToBase:F2}m")
        Assert.True(distToBase <= minStandoff + 1.5f, $"Expected QRF {id} holding at standoff edge (~{minStandoff:F2}m), was {distToBase:F2}m")
        Assert.Equal(None, m.MoveTarget)
