module StayBehind.Core.Tests.SabotagePe8Tests

open System
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private mastId = NodeId Sabotage.RelayMastPe8FixtureId

let private scenario (enableQrf: bool) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            EnableQrfTimer = enableQrf
            QrfTriggerDurationSeconds = 120.0f
            Soldiers = [| ({ Id = "soldier-1"; Position = v 0.0f 0.0f } : SoldierSpawnDto) |]
            Patrol = [| ({ Id = "patrol-1"; Position = v 0.0f -200.0f; Waypoints = [| v 0.0f -200.0f |] } : PatrolAiSpawnDto) |] }
    Interop.CreateSlice1Scenario cfg

let private withFixture (id: NodeId) (kind: TacticalFixtureKind) (pos: Vec3) (state: SimulationState) : SimulationState =
    let fixture = Sabotage.createInitialFixture id kind pos "Test Fixture"
    { state with TacticalFixtures = Map.add id fixture state.TacticalFixtures }

let private withPe8 (count: int) (state: SimulationState) : SimulationState =
    { state with
        Soldiers = state.Soldiers |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with DelayPe8Charges = count } }) }

let private step (state: SimulationState) (dt: float32) (cmds: PlayerCommandDto list) =
    Interop.Step state dt (List.toArray cmds) emptySensors

let private plant (target: Vec3) = PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", target)

let private fixtureState (state: SimulationState) (id: NodeId) = state.TacticalFixtures.[id].State

[<Fact>]
let ``UseKitItemAt_pe8_arms_exterior_fixture_for_60s_without_alert_or_qrf`` () =
    let st0 = scenario true |> withPe8 1 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.9f 0.0f)
    Assert.True(Loadout.isPositionedKitKey "pe8")
    let r = step st0 0.0f [ plant (v 2.9f 0.0f) ]
    Assert.Equal(0, r.State.Soldiers.[ActorId "soldier-1"].Loadout.DelayPe8Charges)
    Assert.Equal(DelayArmed 60.0f, fixtureState r.State mastId)
    Assert.Contains(r.Events, fun e -> e.Kind = SimEventKind.Pe8Armed && e.ActorId = "soldier-1" && e.TargetId = Sabotage.RelayMastPe8FixtureId)
    Assert.DoesNotContain(r.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.True(r.State.QrfRemainingSeconds.IsNone)
    Assert.False(r.Snapshot.HasQrfTimer)
    let dto = r.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = Sabotage.RelayMastPe8FixtureId)
    Assert.Equal(TacticalFixtureStateKind.DelayArmed, dto.State)
    Assert.Equal(60.0f, dto.TimerRemainingSeconds)
    // a real step does not shorten the fuse on the plant tick
    let ticked = step st0 1.0f [ plant (v 2.9f 0.0f) ]
    Assert.Equal(DelayArmed 60.0f, fixtureState ticked.State mastId)

[<Fact>]
let ``Pe8_plant_rejects_out_of_range_zero_count_dead_interior_and_already_armed_and_keeps_16_command_kinds`` () =
    let good = scenario false |> withPe8 1 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.9f 0.0f)
    let assertRejected (state: SimulationState) (target: Vec3) =
        let r = step state 0.0f [ plant target ]
        Assert.Equal(state, r.State)
        Assert.Empty(r.Events)
    assertRejected (scenario false |> withPe8 1 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 3.1f 0.0f)) (v 3.1f 0.0f)
    assertRejected (withPe8 0 good) (v 2.9f 0.0f)
    assertRejected { good with Soldiers = good.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 }) } (v 2.9f 0.0f)
    assertRejected (scenario false |> withPe8 1 |> withFixture mastId TacticalFixtureKind.InteriorThermiteTarget (v 2.9f 0.0f)) (v 2.9f 0.0f)
    let alreadyArmed = { good with TacticalFixtures = Map.add mastId { good.TacticalFixtures.[mastId] with State = DelayArmed 30.0f } good.TacticalFixtures }
    let r = step alreadyArmed 0.0f [ plant (v 2.9f 0.0f) ]
    Assert.Equal(DelayArmed 30.0f, fixtureState r.State mastId)
    Assert.Equal(1, r.State.Soldiers.[ActorId "soldier-1"].Loadout.DelayPe8Charges)
    Assert.DoesNotContain(r.Events, fun e -> e.Kind = SimEventKind.Pe8Armed)
    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)
    Assert.True(Loadout.isPositionedKitKey "pe8")
    Assert.False(Loadout.isPositionedKitKey "pe8:aim@1,2")

[<Fact>]
let ``Armed_pe8_counts_down_then_blasts_and_starts_qrf_if_squad_still_in_raid`` () =
    let st0 = scenario true |> withPe8 1 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
    let mutable cur = (step st0 0.0f [ plant (v 2.0f 0.0f) ]).State
    let mutable qrfSeen = false
    for _ in 1..59 do
        let r = step cur 1.0f []
        qrfSeen <- qrfSeen || (r.Events |> Array.exists (fun e -> e.Kind = SimEventKind.QrfTriggered))
        cur <- r.State
    Assert.False(qrfSeen)
    Assert.Equal(DelayArmed 1.0f, fixtureState cur mastId)
    Assert.True(cur.QrfRemainingSeconds.IsNone)
    let blast = step cur 1.0f []
    Assert.Equal(DestroyedBlast, fixtureState blast.State mastId)
    Assert.Contains(blast.Events, fun e -> e.Kind = SimEventKind.FixtureDestroyed && e.TargetId = Sabotage.RelayMastPe8FixtureId)
    Assert.Contains(blast.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.True(blast.State.QrfRemainingSeconds.IsSome)
    Assert.Equal(TacticalFixtureStateKind.DestroyedBlast, (blast.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = Sabotage.RelayMastPe8FixtureId)).State)

[<Fact>]
let ``Arming_relay_mast_sets_IsRelayRigged_without_QrfTriggered_and_Interact_on_relay_no_longer_rigs`` () =
    let relayNode = Logistics.createCommsRelayNode ()
    let st0 =
        scenario true
        |> withPe8 1
        |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
        |> fun st ->
            { st with
                LootNodes = Map.add relayNode.Id relayNode st.LootNodes
                StagedDemolitionParts = 2
                StagedRelayCodes = 2 }
    Assert.True(Simulation.canRigRelay st0)
    let armed = step st0 0.1f [ plant (v 2.0f 0.0f) ]
    Assert.True(armed.State.IsRelayRigged)
    Assert.True(armed.Snapshot.IsRelayRigged)
    Assert.DoesNotContain(armed.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    let next = step armed.State 0.1f []
    Assert.True(next.State.IsRelayRigged)
    Assert.DoesNotContain(next.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.False(Simulation.canRigRelay armed.State)

    // Interact on relay-comms no longer rigs, even with demolition parts and relay codes staged
    let atRelay =
        { st0 with
            Soldiers = st0.Soldiers |> Map.map (fun _ s -> { s with Position = relayNode.Position }) }
    let mutable cur = (step atRelay 0.1f [ PlayerCommandDto.Interact("soldier-1", "relay-comms") ]).State
    for _ in 1..60 do
        cur <- (step cur 0.1f []).State
    Assert.False(cur.IsRelayRigged)
    Assert.True(cur.Soldiers.[ActorId "soldier-1"].ActiveInteraction.IsNone)
