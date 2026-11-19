module StayBehind.Core.Tests.SabotageThermiteTests

open System
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private patrolId = ActorId "patrol-1"

let private scenario (enableQrf: bool) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            EnableQrfTimer = enableQrf
            QrfTriggerDurationSeconds = 120.0f
            Soldiers = [| ({ Id = "soldier-1"; Position = v 0.0f 0.0f } : SoldierSpawnDto) |]
            Patrol = [| ({ Id = "patrol-1"; Position = v 0.0f 10.0f; Waypoints = [| v 0.0f 10.0f |] } : PatrolAiSpawnDto) |] }
    let st = Interop.CreateSlice1Scenario cfg
    { st with
        Patrol =
            st.Patrol
            |> Map.map (fun _ p ->
                { p with
                    Hp = 60
                    Facing = Vec3.create 0.0f 0.0f 1.0f
                    IsCampfireWarmer = false
                    MoveTarget = None
                    Awareness = 0.0f }) }

let private withFixture (id: string) (kind: TacticalFixtureKind) (pos: Vec3) (fstate: TacticalFixtureState) (state: SimulationState) =
    let fixture = { Sabotage.createInitialFixture (NodeId id) kind pos "Test Fixture" with State = fstate }
    { state with TacticalFixtures = Map.add (NodeId id) fixture state.TacticalFixtures }

let private withThermite (count: int) (state: SimulationState) =
    { state with
        Soldiers = state.Soldiers |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with ThermiteCharges = count } }) }

let private step (state: SimulationState) (dt: float32) (cmds: PlayerCommandDto list) (sensors: SensorSnapshotDto) =
    Interop.Step state dt (List.toArray cmds) sensors

let private plant (target: Vec3) = PlayerCommandDto.UseKitItemAt("soldier-1", "thermite", target)

let private fixtureState (state: SimulationState) (id: string) = state.TacticalFixtures.[NodeId id].State

let private sightTo (fixtureId: string) (hasLos: bool) =
    SensorSnapshotDto(
        Array.empty,
        [| { ObserverId = "patrol-1"
             TargetId = fixtureId
             HasLineOfSight = hasLos
             TargetCover = CoverGrade.None
             Distance = 8.0f } |]
    )

[<Fact>]
let ``UseKitItemAt_thermite_burns_interior_fixture_8s_to_DestroyedSilent_with_no_loud_event`` () =
    let st0 =
        scenario true
        |> withThermite 1
        |> withFixture "server-1" TacticalFixtureKind.InteriorThermiteTarget (v 2.0f 0.0f) Intact
    Assert.True(Loadout.isPositionedKitKey "thermite")
    let r = step st0 0.0f [ plant (v 2.0f 0.0f) ] emptySensors
    Assert.Equal(0, r.State.Soldiers.[ActorId "soldier-1"].Loadout.ThermiteCharges)
    Assert.Equal(BurningThermite 8.0f, fixtureState r.State "server-1")
    Assert.Contains(r.Events, fun e -> e.Kind = SimEventKind.ThermiteStarted && e.ActorId = "soldier-1" && e.TargetId = "server-1")
    let all = ResizeArray<SimEventDto>(r.Events)
    let mutable cur = r.State
    for _ in 1..7 do
        let s = step cur 1.0f [] emptySensors
        all.AddRange s.Events
        cur <- s.State
    Assert.Equal(BurningThermite 1.0f, fixtureState cur "server-1")
    let last = step cur 1.0f [] emptySensors
    all.AddRange last.Events
    Assert.Equal(DestroyedSilent, fixtureState last.State "server-1")
    let destroyed = all |> Seq.filter (fun e -> e.Kind = SimEventKind.FixtureDestroyed) |> Seq.toList
    Assert.Single destroyed |> ignore
    Assert.Equal(AcousticTier.MeleeSilent, destroyed.Head.AcousticTier)
    Assert.DoesNotContain(all, fun e -> e.Kind = SimEventKind.QrfTriggered || e.Kind = SimEventKind.ShotFired)
    Assert.True(last.State.QrfRemainingSeconds.IsNone)
    Assert.Equal(
        TacticalFixtureStateKind.DestroyedSilent,
        (last.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "server-1")).State
    )

[<Fact>]
let ``Thermite_plant_rejects_exterior_out_of_range_zero_count_and_dead`` () =
    let good =
        scenario false
        |> withThermite 1
        |> withFixture "server-1" TacticalFixtureKind.InteriorThermiteTarget (v 2.9f 0.0f) Intact
    let assertRejected (state: SimulationState) (target: Vec3) =
        let r = step state 0.0f [ plant target ] emptySensors
        Assert.Equal(state, r.State)
        Assert.Empty(r.Events)
    assertRejected
        (scenario false
         |> withThermite 1
         |> withFixture "server-1" TacticalFixtureKind.InteriorThermiteTarget (v 3.1f 0.0f) Intact)
        (v 3.1f 0.0f)
    assertRejected (withThermite 0 good) (v 2.9f 0.0f)
    assertRejected
        { good with Soldiers = good.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 }) }
        (v 2.9f 0.0f)
    assertRejected
        (scenario false
         |> withThermite 1
         |> withFixture "mast" TacticalFixtureKind.ExteriorPe8Target (v 2.9f 0.0f) Intact)
        (v 2.9f 0.0f)
    let accepted = step good 0.0f [ plant (v 2.9f 0.0f) ] emptySensors
    Assert.Equal(BurningThermite 8.0f, fixtureState accepted.State "server-1")

let private burningScenario () =
    scenario true
    |> withFixture "server-1" TacticalFixtureKind.InteriorThermiteTarget (v 0.0f 18.0f) (BurningThermite 5.0f)

[<Fact>]
let ``Patrol_with_los_to_burning_fixture_investigates_and_starts_radio_qrf`` () =
    let r = step (burningScenario ()) 0.25f [] (sightTo "server-1" true)
    let p = r.State.Patrol.[patrolId]
    Assert.Equal(Engaging, p.Posture)
    Assert.True(r.Snapshot.Patrol.[0].IsSeekingRadioCover)
    Assert.True(r.State.SiteRadioConfirmRemainingSeconds.IsNone)
    Assert.True(r.State.QrfRemainingSeconds.IsNone)
    // the witness seeks cover, emits RadioCallStarted, and completes transmission to start QRF countdown
    let mutable cur = r.State
    let mutable radioStarted = false
    let mutable qrf = false
    for _ in 1..40 do
        let s = step cur 0.25f [] (sightTo "server-1" true)
        radioStarted <- radioStarted || (s.Events |> Array.exists (fun e -> e.Kind = SimEventKind.RadioCallStarted))
        qrf <- qrf || (s.Events |> Array.exists (fun e -> e.Kind = SimEventKind.QrfTriggered))
        cur <- s.State
    Assert.True(radioStarted)
    Assert.True(qrf)
    Assert.True(cur.QrfRemainingSeconds.IsSome)

[<Fact>]
let ``No_los_or_smoke_masked_los_leaves_patrol_unaware`` () =
    let baseline = burningScenario ()
    let noLos = step baseline 0.25f [] (sightTo "server-1" false)
    Assert.NotEqual(Investigating, noLos.State.Patrol.[patrolId].Posture)
    Assert.True(noLos.State.SiteRadioConfirmRemainingSeconds.IsNone)
    Assert.True(noLos.State.QrfRemainingSeconds.IsNone)
    let cloud : ActiveSmokeCloud =
        { Id = 1
          ThrowerId = ActorId "soldier-1"
          Center = v 0.0f 14.0f
          Radius = 5.5f
          FuseRemainingSeconds = 0.0f
          RemainingSeconds = 14.0f
          TotalSeconds = 14.0f }
    let smoked = step { baseline with ActiveSmokeClouds = [ cloud ] } 0.25f [] (sightTo "server-1" true)
    Assert.Equal(noLos.State.Patrol.[patrolId].Posture, smoked.State.Patrol.[patrolId].Posture)
    Assert.True(smoked.State.SiteRadioConfirmRemainingSeconds.IsNone)
    Assert.True(smoked.State.QrfRemainingSeconds.IsNone)

[<Fact>]
let ``Destroyed_generator_or_vehicle_extends_qrf_countdown_and_wave_arrival_by_50_percent`` () =
    let armedMast (state: SimulationState) =
        withFixture Sabotage.RelayMastPe8FixtureId TacticalFixtureKind.ExteriorPe8Target (v 40.0f 0.0f) (DelayArmed 0.5f) state
    let trigger (state: SimulationState) = step state 1.0f [] emptySensors
    let normal = trigger (scenario true |> armedMast)
    Assert.Equal(Some 120.0f, normal.State.QrfRemainingSeconds)
    for id in [ "generator-1"; "patrol-vehicle-2" ] do
        let st =
            scenario true
            |> withFixture id TacticalFixtureKind.InteriorThermiteTarget (v 20.0f 0.0f) DestroyedSilent
            |> armedMast
        let r = trigger st
        Assert.Contains(r.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
        Assert.Equal(Some 180.0f, r.State.QrfRemainingSeconds)
        // still counting down past the normal 120 s arrival
        let mutable cur = r.State
        for _ in 1..125 do
            cur <- (step cur 1.0f [] emptySensors).State
        Assert.Equal(InProgress, cur.Outcome)
        Assert.True(cur.QrfRemainingSeconds.Value > 50.0f)
    // a non-infrastructure wreck does not degrade
    let other =
        scenario true
        |> withFixture "server-1" TacticalFixtureKind.InteriorThermiteTarget (v 20.0f 0.0f) DestroyedSilent
        |> armedMast
    Assert.Equal(Some 120.0f, (trigger other).State.QrfRemainingSeconds)
    // relay rack burn rigs the relay with no QRF
    let rack =
        scenario true
        |> withFixture Sabotage.RelayRackThermiteFixtureId TacticalFixtureKind.InteriorThermiteTarget (v 20.0f 0.0f) (BurningThermite 5.0f)
    let rr = step rack 1.0f [] emptySensors
    Assert.True(rr.State.IsRelayRigged)
    Assert.DoesNotContain(rr.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.True(rr.State.QrfRemainingSeconds.IsNone)
