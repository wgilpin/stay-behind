namespace StayBehind.Core

/// Delay-fuzed PE8 planting, countdown and blast on exterior sabotage fixtures.
/// Runs ahead of the main step so a blast reaches the QRF trigger scan like a claymore.
module SabotageFixtures =
    /// How far from the clicked point a fixture may sit and still be targeted.
    let TargetSnapRadiusMeters = 2.0f

    let private isMast (fixture: TacticalFixture) : bool =
        NodeId.value fixture.Id = Sabotage.RelayMastPe8FixtureId

    let private isMastSabotaged (fixture: TacticalFixture) : bool =
        isMast fixture
        && (match fixture.State with
            | DelayArmed _
            | DestroyedBlast -> true
            | _ -> false)

    /// True when a living soldier carries PE8 and the relay mast is still intact.
    let canRigRelay (state: SimulationState) : bool =
        state.TacticalFixtures
        |> Map.exists (fun _ f -> isMast f && f.State = Intact)
        && state.Soldiers |> Map.exists (fun _ s -> s.Hp > 0 && s.Loadout.DelayPe8Charges > 0)

    let private tryPlant
        (actorId: ActorId)
        (target: Vec3)
        (soldiers: Map<ActorId, SoldierState>)
        (fixtures: Map<NodeId, TacticalFixture>)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<NodeId, TacticalFixture> * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when soldier.Hp > 0 && soldier.Loadout.DelayPe8Charges > 0 ->
            let flatTarget = Vec3.flattenXZ target
            let candidate =
                fixtures
                |> Map.toSeq
                |> Seq.map snd
                |> Seq.filter (fun f ->
                    f.Kind = TacticalFixtureKind.ExteriorPe8Target
                    && f.State = Intact
                    && Vec3.distance (Vec3.flattenXZ f.Position) flatTarget <= TargetSnapRadiusMeters)
                |> Seq.sortBy (fun f -> Vec3.distance (Vec3.flattenXZ f.Position) flatTarget)
                |> Seq.tryHead
            match candidate with
            | Some fixture when Vec3.distance (Vec3.flattenXZ fixture.Position) (Vec3.flattenXZ soldier.Position) <= Sabotage.PlantRangeMeters + 1e-3f ->
                let updated =
                    { soldier with
                        Loadout = { soldier.Loadout with DelayPe8Charges = soldier.Loadout.DelayPe8Charges - 1 }
                        ActiveOrder = Hold
                        ActiveInteraction = None
                        IsSprinting = false }
                Map.add actorId updated soldiers,
                Map.add fixture.Id { fixture with State = DelayArmed Sabotage.Pe8DelaySeconds } fixtures,
                Pe8Armed(actorId, fixture.Id, fixture.Position) :: revEvents
            | _ -> soldiers, fixtures, revEvents
        | _ -> soldiers, fixtures, revEvents

    let private tick (dt: float32) (fixture: TacticalFixture) (revEvents: SimEvent list) : TacticalFixture * SimEvent list =
        match fixture.State with
        | DelayArmed remaining when dt > 0.0f ->
            let next = remaining - dt
            if next <= 0.0f then
                { fixture with State = DestroyedBlast }, FixtureDestroyed(fixture.Id, fixture.Position, true) :: revEvents
            else
                { fixture with State = DelayArmed next }, revEvents
        | _ -> fixture, revEvents

    /// Ticks fixtures armed before this step, then applies `pe8` plants (new fuses start at full length).
    /// Returns reversed events.
    let step
        (state: SimulationState)
        (commands: PlayerCommand list)
        (dt: float32)
        : SimulationState * SimEvent list =
        let hasPlant =
            commands |> List.exists (function UseKitItemAt(_, key, _) -> Loadout.isPe8KitKey key | _ -> false)
        let hasArmed =
            state.TacticalFixtures |> Map.exists (fun _ f -> match f.State with DelayArmed _ -> true | _ -> false)
        if not hasPlant && not hasArmed then
            state, []
        else
            let ticked, revTickEvents =
                state.TacticalFixtures
                |> Map.fold
                    (fun (acc, ev) id f ->
                        let f2, ev2 = tick dt f ev
                        Map.add id f2 acc, ev2)
                    (Map.empty, [])
            let soldiers, fixtures, revEvents =
                commands
                |> List.fold
                    (fun (s, f, ev) command ->
                        match command with
                        | UseKitItemAt(actorId, key, target) when Loadout.isPe8KitKey key -> tryPlant actorId target s f ev
                        | _ -> s, f, ev)
                    (state.Soldiers, ticked, revTickEvents)
            { state with
                Soldiers = soldiers
                TacticalFixtures = fixtures
                IsRelayRigged = state.IsRelayRigged || (fixtures |> Map.exists (fun _ f -> isMastSabotaged f)) },
            revEvents
