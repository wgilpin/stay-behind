module StayBehind.Core.Tests.SabotageResolutionTests

open StayBehind.Core
open Xunit

let private withFixture (id: string) (kind: TacticalFixtureKind) (fstate: TacticalFixtureState) (raid: SimulationState) =
    let fixture =
        { Sabotage.createInitialFixture (NodeId id) kind (Vec3.create 0.0f 0.0f 0.0f) "Test Fixture" with State = fstate }
    { raid with TacticalFixtures = Map.add (NodeId id) fixture raid.TacticalFixtures }

let private newOp () =
    let baseOp = Operation.createNewWithSeed 999u
    { baseOp with
        TargetSite = RoadsideRelay
        ParishAlert = 10
        Supplies = { baseOp.Supplies with DemolitionParts = 2; RelayCodes = 2 } }

/// The raid starts with no sabotage recorded: `IsRelayRigged` is false and the fold reads the fixtures.
let private startRaid (op: OperationState) =
    let raid = Operation.beginRaid op
    { raid with IsRelayRigged = false; TacticalFixtures = Map.empty }

let private allSoldiers (raid: SimulationState) = raid.Soldiers |> Map.keys |> Seq.toList

[<Fact>]
let ``Extract_with_armed_relay_pe8_resolves_blast_off_map_to_victory_with_post_blast_alert`` () =
    let op = newOp ()
    let raid =
        startRaid op
        |> withFixture Sabotage.RelayMastPe8FixtureId TacticalFixtureKind.ExteriorPe8Target (DelayArmed 30.0f)
    let folded = Operation.resolveRaid op { raid with Outcome = Victory(allSoldiers raid, []) }
    Assert.Equal(OperationOutcome.OperationVictory, folded.Outcome)
    Assert.Equal(op.ParishAlert + Sabotage.PostBlastAlertBonus, folded.ParishAlert)

[<Fact>]
let ``Extract_with_thermited_relay_rack_wins_with_no_alert_bonus`` () =
    let op = newOp ()
    let raid =
        startRaid op
        |> withFixture Sabotage.RelayRackThermiteFixtureId TacticalFixtureKind.InteriorThermiteTarget DestroyedSilent
    let folded = Operation.resolveRaid op { raid with Outcome = Victory(allSoldiers raid, []) }
    Assert.Equal(OperationOutcome.OperationVictory, folded.Outcome)
    Assert.Equal(op.ParishAlert, folded.ParishAlert)

[<Fact>]
let ``Wiped_squad_never_wins_and_unrecovered_charges_are_forfeited`` () =
    let op = { newOp () with Armoury = { (newOp ()).Armoury with DelayPe8Charges = 1; ThermiteCharges = 1 } }
    let armed =
        startRaid op
        |> withFixture Sabotage.RelayMastPe8FixtureId TacticalFixtureKind.ExteriorPe8Target (DelayArmed 30.0f)
    let ids = allSoldiers armed

    // Wiped squad: nobody extracted, every soldier KIA, mast still armed -> no victory.
    let wipedRaid =
        { armed with
            Soldiers =
                armed.Soldiers
                |> Map.map (fun _ s ->
                    { s with Hp = 0; Loadout = { s.Loadout with DelayPe8Charges = 1; ThermiteCharges = 1 } })
            Outcome = Victory([], ids) }
    let wiped = Operation.resolveRaid op wipedRaid
    Assert.NotEqual(OperationOutcome.OperationVictory, wiped.Outcome)
    Assert.Equal(OperationOutcome.OperationDefeat, wiped.Outcome)
    Assert.Equal(op.Armoury.DelayPe8Charges, wiped.Armoury.DelayPe8Charges)
    Assert.Equal(op.Armoury.ThermiteCharges, wiped.Armoury.ThermiteCharges)

    // Never sabotaged: extracting alone does not win, and the campaign stays playable.
    let clean = startRaid op
    let notSabotaged = Operation.resolveRaid op { clean with Outcome = Victory(allSoldiers clean, []) }
    Assert.NotEqual(OperationOutcome.OperationVictory, notSabotaged.Outcome)
    Assert.Equal(OperationOutcome.OperationActive, notSabotaged.Outcome)
    Assert.Equal(op.ParishAlert, notSabotaged.ParishAlert)

    // A KIA soldier holding a charge forfeits it while a rigged relay still wins via the survivor.
    let first = List.head ids
    let rest = List.tail ids
    let mixedRaid =
        { armed with
            Soldiers =
                armed.Soldiers
                |> Map.map (fun id s ->
                    if id = first then
                        { s with Hp = 0; Loadout = { s.Loadout with DelayPe8Charges = 1 } }
                    else
                        s)
            Outcome = Victory(rest, [ first ]) }
    let mixed = Operation.resolveRaid op mixedRaid
    Assert.Equal(OperationOutcome.OperationVictory, mixed.Outcome)
    Assert.Equal(op.Armoury.DelayPe8Charges, mixed.Armoury.DelayPe8Charges)
    Assert.True(mixed.Roster.[first].IsDead)
