module StayBehind.Core.Tests.RadioAlarmChainTests

open System
open StayBehind.Core
open Xunit

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private makeSightline (observerId: string) (targetId: string) (hasLos: bool) (dist: float32) =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = hasLos
      TargetCover = CoverGrade.None
      Distance = dist }

let private makeAlarmState
    (soldiers: (string * Vec3 * SoldierLoadout * ActiveWeaponSlot * int * int) list)
    (patrols: (string * Vec3 * Vec3) list)
    (enableQrf: bool) =
    let cfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let scenarioCfg : Slice1ScenarioConfigDto =
        { cfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            TrackAmmo = true
            EnableQrfTimer = enableQrf
            QrfTriggerDurationSeconds = 90.0f
            EnablePatrolRunners = false
            Seed = 1101u
            Soldiers = [| for id, pos, _, _, _, _ in soldiers -> { Id = id; Position = pos } |]
            Patrol = [| for id, pos, _ in patrols -> { Id = id; Position = pos; Waypoints = [| pos |] } |] }
    let baseState = Interop.CreateSlice1Scenario scenarioCfg
    let customSoldiers =
        soldiers
        |> List.fold (fun acc (id, _, loadout, slot, ammoRifle, ammo22) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun s ->
                { s with
                    Loadout = loadout
                    ActiveWeaponSlot = slot
                    AmmoRounds = ammoRifle
                    Ammo22LrRounds = ammo22 }))) baseState.Soldiers
    let customPatrol =
        patrols
        |> List.fold (fun acc (id, _, facing) ->
            acc
            |> Map.change (ActorId id) (Option.map (fun p ->
                { p with
                    Hp = 60
                    Facing = facing
                    IsCampfireWarmer = false
                    RestStance = SoldierStance.Standing
                    Stance = SoldierStance.Standing
                    MoveTarget = None }))) baseState.Patrol
    { baseState with
        Soldiers = customSoldiers
        Patrol = customPatrol }

let private steerToward (fromPos: Vec3) (toPos: Vec3) (actorId: string) =
    let delta = Vec3.flattenXZ (Vec3.sub toPos fromPos)
    let dir = if Vec3.lengthSq delta > 1e-6f then Vec3.normalize delta else Vec3.zero
    { ActorId = actorId; Steer = dir }

[<Fact>]
let ``Corpse_sighting_walks_to_body_inspects_then_discovers_and_seeks_radio_cover`` () =
    let forwardZ = v 0.0f 1.0f
    let s2Loadout = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr }
    let corpsePos = v 0.0f 6.0f
    let st0 =
        makeAlarmState
            [ "soldier-2", v 0.0f 30.0f, s2Loadout, ActiveWeaponSlot.Primary, 0, 10 ]
            [ "patrol-1", corpsePos, forwardZ
              "patrol-2", v 0.0f 0.0f, forwardZ
              "patrol-3", v 6.0f 0.0f, forwardZ ]
            true

    let killed =
        Interop.Step
            st0
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-2" "patrol-1" true 24.0f |]))
    let corpseId = NodeId "corpse-patrol-1"
    Assert.False(killed.State.LootNodes.[corpseId].IsCorpseDiscovered)

    // Step until patrol-2 sees corpse 6m ahead and walks part-way (still ~3m away > 2.2m)
    let mutable cur = killed.State
    let sightCorpse () =
        let p2 = cur.Patrol.[ActorId "patrol-2"]
        let d = Vec3.distance (Vec3.flattenXZ p2.Position) (Vec3.flattenXZ corpsePos)
        let steer = steerToward p2.Position corpsePos "patrol-2"
        SensorSnapshotDto([| steer |], [| makeSightline "patrol-2" "corpse-patrol-1" true d |])

    let s1 = Interop.Step cur 0.25f Array.empty (sightCorpse ())
    cur <- s1.State
    let s2 = Interop.Step cur 0.45f Array.empty (sightCorpse ())
    cur <- s2.State

    let p2Mid = cur.Patrol.[ActorId "patrol-2"]
    let distMid = Vec3.distance (Vec3.flattenXZ p2Mid.Position) (Vec3.flattenXZ corpsePos)
    Assert.True(distMid > 2.2f && distMid < 4.5f, $"Expected patrol-2 ~3m away, got {distMid:F2}m")
    Assert.Equal(ApproachingCorpse(corpseId, corpsePos), p2Mid.AlarmPhase)
    Assert.False(cur.LootNodes.[corpseId].IsCorpseDiscovered)
    Assert.Equal(Dormant, cur.QrfWaveState)

    // Walk until <= 2.2m (enters InspectingCorpse)
    let mutable ticks = 0
    while (match cur.Patrol.[ActorId "patrol-2"].AlarmPhase with InspectingCorpse _ -> false | _ -> true) && ticks < 20 do
        ticks <- ticks + 1
        cur <- (Interop.Step cur 0.2f Array.empty (sightCorpse ())).State

    match cur.Patrol.[ActorId "patrol-2"].AlarmPhase with
    | InspectingCorpse(cid, _, rem) ->
        Assert.Equal(corpseId, cid)
        Assert.True(rem > 0.0f)
    | other -> Assert.Fail($"Expected InspectingCorpse, got {other}")
    Assert.False(cur.LootNodes.[corpseId].IsCorpseDiscovered)

    // Step 1.8s through inspection -> discovers corpse, emits CorpseDiscovered, alerts patrol-3, enters SeekingRadioCover
    let mutable discoveredEvents = ResizeArray<SimEventDto>()
    for _ in 1 .. 9 do
        let step = Interop.Step cur 0.2f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
        discoveredEvents.AddRange(step.Events)
        cur <- step.State

    Assert.True(cur.LootNodes.[corpseId].IsCorpseDiscovered)
    Assert.Contains(discoveredEvents, fun e -> e.Kind = SimEventKind.CorpseDiscovered && e.ActorId = "patrol-2" && e.TargetId = "corpse-patrol-1")
    let p3After = cur.Patrol.[ActorId "patrol-3"]
    Assert.Equal(Investigating, p3After.Posture)
    Assert.True(p3After.Awareness >= Acoustics.DefaultInvestigateAwareness)

    let p2After = cur.Patrol.[ActorId "patrol-2"]
    match p2After.AlarmPhase with
    | SeekingRadioCover _ -> ()
    | other -> Assert.Fail($"Expected SeekingRadioCover after inspection, got {other}")
    Assert.Equal(Some corpsePos, p2After.KnownThreatPosition)
    Assert.Equal(Dormant, cur.QrfWaveState)

[<Fact>]
let ``Interop_maps_RadioCallStarted_trailing_enum_and_patrol_radio_flags`` () =
    Assert.Equal(20, int SimEventKind.CheckInMissed)
    Assert.Equal(28, int SimEventKind.FixtureDestroyed)
    Assert.Equal(29, int SimEventKind.RadioCallStarted)

    let st0 =
        makeAlarmState
            [ "soldier-1", v 0.0f 20.0f, Loadout.emptyLoadout, ActiveWeaponSlot.Primary, 30, 0 ]
            [ "patrol-1", v 0.0f 0.0f, v 0.0f 1.0f
              "patrol-2", v 4.0f 0.0f, v 0.0f 1.0f ]
            true
    let stWithPhases =
        { st0 with
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some(v 0.0f 10.0f)
                        AlarmPhase = SeekingRadioCover(v 0.0f 10.0f, None, 0.4f) }))
                |> Map.change (ActorId "patrol-2") (Option.map (fun m ->
                    { m with
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some(v 0.0f 10.0f)
                        AlarmPhase = TransmittingRadio(v 4.0f 0.0f, 3.5f) })) }
    let snap = Interop.ToSnapshot stWithPhases
    let p1Dto = snap.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2Dto = snap.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(p1Dto.IsSeekingRadioCover)
    Assert.False(p1Dto.IsRadioCalling)
    Assert.False(p2Dto.IsSeekingRadioCover)
    Assert.True(p2Dto.IsRadioCalling)

[<Fact>]
let ``SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once`` () =
    let threatPos = v 0.0f 12.0f
    let coverPos = v 3.0f 0.0f
    let st0 =
        makeAlarmState
            [ "soldier-1", v 0.0f 40.0f, Loadout.emptyLoadout, ActiveWeaponSlot.Primary, 30, 0 ]
            [ "patrol-1", v 0.0f 0.0f, v 0.0f 1.0f ]
            true

    // 1. With aligned NearbyCover: walks to cover, transitions to TransmittingRadio, halts, emits RadioCallStarted once
    let seekingCoverState =
        { st0 with
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some threatPos
                        AlarmPhase = SeekingRadioCover(threatPos, None, 3.0f) })) }
    let nearbyEntry : NearbyCoverEntryDto =
        { ActorId = "patrol-1"
          Position = coverPos
          Grade = CoverGrade.High
          Normal = v 0.0f 1.0f }

    let mutable curCover = seekingCoverState
    let radioEventsCover = ResizeArray<SimEventDto>()
    for _ in 1 .. 10 do
        let p1 = curCover.Patrol.[ActorId "patrol-1"]
        let steers =
            match p1.MoveTarget with
            | Some mt -> [| steerToward p1.Position mt "patrol-1" |]
            | None -> Array.empty
        let step = Interop.Step curCover 0.25f Array.empty (SensorSnapshotDto(steers, Array.empty, Array.empty, [| nearbyEntry |]))
        for e in step.Events do
            if e.Kind = SimEventKind.RadioCallStarted then
                radioEventsCover.Add(e)
        curCover <- step.State

    Assert.Single(radioEventsCover) |> ignore
    Assert.Equal("patrol-1", radioEventsCover.[0].ActorId)
    Assert.True(Vec3.distance (Vec3.flattenXZ radioEventsCover.[0].Position) (Vec3.flattenXZ coverPos) <= 0.3f)
    let p1AfterCover = curCover.Patrol.[ActorId "patrol-1"]
    Assert.Equal(None, p1AfterCover.MoveTarget)
    Assert.Equal(SoldierStance.Kneeling, p1AfterCover.Stance)
    match p1AfterCover.AlarmPhase with
    | TransmittingRadio _ -> ()
    | other -> Assert.Fail($"Expected TransmittingRadio after reaching cover, got {other}")

    // 2. With no NearbyCover: crouch fallback elapses and enters TransmittingRadio without deadlocking
    let seekingOpenState =
        { st0 with
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some threatPos
                        AlarmPhase = SeekingRadioCover(threatPos, None, 0.4f) })) }
    let mutable curOpen = seekingOpenState
    let radioEventsOpen = ResizeArray<SimEventDto>()
    for _ in 1 .. 6 do
        let step = Interop.Step curOpen 0.25f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
        for e in step.Events do
            if e.Kind = SimEventKind.RadioCallStarted then
                radioEventsOpen.Add(e)
        curOpen <- step.State

    Assert.Single(radioEventsOpen) |> ignore
    Assert.Equal("patrol-1", radioEventsOpen.[0].ActorId)
    let p1Open = curOpen.Patrol.[ActorId "patrol-1"]
    Assert.Equal(None, p1Open.MoveTarget)
    Assert.Equal(SoldierStance.Kneeling, p1Open.Stance)
    match p1Open.AlarmPhase with
    | TransmittingRadio _ -> ()
    | other -> Assert.Fail($"Expected TransmittingRadio after crouch fallback, got {other}")

[<Fact>]
let ``Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF`` () =
    let threatPos = v 0.0f 10.0f
    let corpseId = NodeId "corpse-patrol-x"
    let st0 =
        makeAlarmState
            [ "soldier-1", v 0.0f 40.0f, Loadout.emptyLoadout, ActiveWeaponSlot.Primary, 30, 0 ]
            [ "patrol-1", v 0.0f 0.0f, v 0.0f 1.0f ]
            true

    let phasesToCancel =
        [ ApproachingCorpse(corpseId, threatPos)
          InspectingCorpse(corpseId, threatPos, 1.0f)
          SeekingRadioCover(threatPos, None, 0.3f)
          TransmittingRadio(v 0.0f 0.0f, 1.5f) ]

    for phase in phasesToCancel do
        let killedState =
            { st0 with
                Patrol =
                    st0.Patrol
                    |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                        { m with
                            Hp = 0
                            Posture = Investigating
                            AlarmPhase = phase })) }
        let mutable cur = killedState
        for _ in 1 .. 20 do
            let step = Interop.Step cur 0.5f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
            Assert.DoesNotContain(step.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
            Assert.Equal(Dormant, step.State.QrfWaveState)
            Assert.Equal(NoAlarm, step.State.Patrol.[ActorId "patrol-1"].AlarmPhase)
            cur <- step.State

    // Living caller completing TransmittingRadio resets AlarmPhase = NoAlarm, sets Countdown, emits QrfTriggered
    let txState =
        { st0 with
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Hp = 60
                        Posture = Engaging
                        Awareness = 1.0f
                        KnownThreatPosition = Some threatPos
                        AlarmPhase = TransmittingRadio(v 0.0f 0.0f, 3.5f) })) }
    let mutable txCur = txState
    let mutable qrfCount = 0
    for _ in 1 .. 14 do
        let step = Interop.Step txCur 0.25f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
        qrfCount <- qrfCount + (step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered) |> Array.length)
        txCur <- step.State

    Assert.Equal(1, qrfCount)
    Assert.Equal(NoAlarm, txCur.Patrol.[ActorId "patrol-1"].AlarmPhase)
    match txCur.QrfWaveState with
    | Countdown _ -> ()
    | other -> Assert.Fail($"Expected Countdown after completed radio call, got {other}")

[<Fact>]
let ``Awareness_one_without_loud_shot_or_completed_radio_keeps_QRF_dormant_while_loud_acoustics_trigger_immediately`` () =
    // 1. Awareness = 1.0 and Engaging with zero loud shots and no completed TransmittingRadio keeps QRF Dormant
    let st0 =
        makeAlarmState
            [ "soldier-1", v 0.0f 40.0f, Loadout.emptyLoadout, ActiveWeaponSlot.Primary, 30, 0 ]
            [ "patrol-1", v 0.0f 0.0f, v 0.0f 1.0f ]
            true
    let alertedOnly =
        { st0 with
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Awareness = 1.0f
                        Posture = Engaging
                        KnownThreatPosition = Some(v 0.0f 20.0f) })) }
    let stepQuiet = Interop.Step alertedOnly 0.25f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.Equal(Dormant, stepQuiet.State.QrfWaveState)
    Assert.DoesNotContain(stepQuiet.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // 2a. LoudUnsuppressed soldier shot triggers QrfTriggered immediately
    let loudLoadout = { Loadout.emptyLoadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556; FragGrenades = 1; ClaymoreMines = 1 }
    let stLoud =
        makeAlarmState
            [ "soldier-1", v 0.0f 10.0f, loudLoadout, ActiveWeaponSlot.Primary, 30, 0 ]
            [ "patrol-1", v 0.0f 0.0f, v 0.0f 1.0f ]
            true
    let loudShotStep =
        Interop.Step
            stLoud
            0.25f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, [| makeSightline "soldier-1" "patrol-1" true 10.0f |]))
    Assert.Contains(loudShotStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // 2b. Patrol gunfire triggers QrfTriggered immediately
    let patrolFireState =
        { st0 with
            Soldiers = st0.Soldiers |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = v 0.0f 10.0f }))
            Patrol =
                st0.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                    { m with
                        Awareness = 1.0f
                        Posture = Engaging
                        WeaponCooldown = 0.0f
                        Facing = v 0.0f 1.0f })) }
    let patrolFireStep =
        Interop.Step
            patrolFireState
            0.25f
            Array.empty
            (SensorSnapshotDto(Array.empty, [| makeSightline "patrol-1" "soldier-1" true 10.0f |]))
    Assert.Contains(patrolFireStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-1")
    Assert.Contains(patrolFireStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // 2c. Grenade detonation triggers QrfTriggered immediately
    let grenadeThrow =
        Interop.Step stLoud 0.1f [| PlayerCommandDto.ThrowGrenade("soldier-1", v 0.0f 0.0f) |] (SensorSnapshotDto(Array.empty, Array.empty))
    let grenadeBlast =
        Interop.Step grenadeThrow.State 1.7f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.Contains(grenadeBlast.Events, fun e -> e.Kind = SimEventKind.GrenadeDetonated)
    Assert.Contains(grenadeBlast.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // 2d. Loud FixtureDestroyed triggers QrfTriggered immediately
    let pe8Id = NodeId "mast-1"
    let pe8Fixture : TacticalFixture =
        { Id = pe8Id
          Kind = TacticalFixtureKind.ExteriorPe8Target
          Position = v 20.0f 0.0f
          Label = "Mast"
          State = DelayArmed 0.05f }
    let stPe8 = { st0 with TacticalFixtures = Map.ofList [ pe8Id, pe8Fixture ] }
    let pe8Blast = Interop.Step stPe8 0.1f Array.empty (SensorSnapshotDto(Array.empty, Array.empty))
    Assert.Contains(pe8Blast.Events, fun e -> e.Kind = SimEventKind.FixtureDestroyed)
    Assert.Contains(pe8Blast.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
