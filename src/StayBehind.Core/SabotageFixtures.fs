namespace StayBehind.Core

/// Delay-fuzed PE8 and silent thermite sabotage: planting, countdown, burn, patrol spotting and QRF degrade.
/// Runs ahead of the main step so a blast reaches the QRF trigger scan like a claymore.
module SabotageFixtures =
    /// How far from the clicked point a fixture may sit and still be targeted.
    let TargetSnapRadiusMeters = 2.0f

    let private isMast (fixture: TacticalFixture) : bool =
        ParishGarrison.matchesFixtureId Sabotage.RelayMastPe8FixtureId fixture.Id

    let private isMastSabotaged (fixture: TacticalFixture) : bool =
        isMast fixture
        && (match fixture.State with
            | DelayArmed _
            | DestroyedBlast -> true
            | _ -> false)

    let private isRackBurned (fixture: TacticalFixture) : bool =
        ParishGarrison.matchesFixtureId Sabotage.RelayRackThermiteFixtureId fixture.Id
        && (match fixture.State with
            | BurningThermite _
            | DestroyedSilent -> true
            | _ -> false)

    let private isWrecked (fixture: TacticalFixture) : bool =
        match fixture.State with
        | DestroyedSilent
        | DestroyedBlast -> true
        | _ -> false

    /// 1.5x once any generator or patrol vehicle is wrecked, else 1x. Applied when a QRF countdown starts.
    let qrfDurationScale (state: SimulationState) : float32 =
        if state.TacticalFixtures
           |> Map.exists (fun id f -> isWrecked f && Sabotage.isQrfInfrastructureId (NodeId.value id)) then
            Sabotage.QrfDegradeFactor
        else
            1.0f

    /// True when a living soldier carries PE8 and the relay mast is still intact.
    let canRigRelay (state: SimulationState) : bool =
        state.TacticalFixtures
        |> Map.exists (fun _ f -> isMast f && f.State = Intact)
        && state.Soldiers |> Map.exists (fun _ s -> s.Hp > 0 && s.Loadout.DelayPe8Charges > 0)

    let private tryStageOrArm
        (requiredKind: TacticalFixtureKind)
        (isThermite: bool)
        (isDormant: bool)
        (isHeadworksGateLocked: bool)
        (actorId: ActorId)
        (target: Vec3)
        (soldiers: Map<ActorId, SoldierState>)
        (fixtures: Map<NodeId, TacticalFixture>)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<NodeId, TacticalFixture> * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when
            soldier.Hp > 0
            && (if isThermite then soldier.Loadout.ThermiteCharges > 0 else soldier.Loadout.DelayPe8Charges > 0) ->
            let flatTarget = Vec3.flattenXZ target
            let candidate =
                fixtures
                |> Map.toSeq
                |> Seq.map snd
                |> Seq.filter (fun f ->
                    f.Kind = requiredKind
                    && f.State = Intact
                    && Vec3.distance (Vec3.flattenXZ f.Position) flatTarget <= TargetSnapRadiusMeters)
                |> Seq.sortBy (fun f -> Vec3.distance (Vec3.flattenXZ f.Position) flatTarget)
                |> Seq.tryHead
            match candidate with
            | Some fixture when Vec3.distance (Vec3.flattenXZ fixture.Position) (Vec3.flattenXZ soldier.Position) <= Sabotage.PlantRangeMeters + 1e-3f ->
                if isHeadworksGateLocked && ParishGarrison.isHeadworksFixtureId fixture.Id then
                    soldiers, fixtures, HeadworksGateBlocked(actorId, fixture.Id, fixture.Position) :: revEvents
                else
                    let nextLoadout =
                        if isThermite then
                            { soldier.Loadout with ThermiteCharges = soldier.Loadout.ThermiteCharges - 1 }
                        else
                            { soldier.Loadout with DelayPe8Charges = soldier.Loadout.DelayPe8Charges - 1 }
                    let updated =
                        { soldier with
                            Loadout = nextLoadout
                            ActiveOrder = Hold
                            ActiveInteraction = None
                            IsSprinting = false }
                    let nextState =
                        match isThermite, isDormant with
                        | false, false -> DelayArmed Sabotage.Pe8DelaySeconds
                        | false, true -> DormantPe8
                        | true, false -> BurningThermite Sabotage.ThermiteBurnSeconds
                        | true, true -> DormantThermite
                    let ev =
                        if isDormant then DormantChargeStaged(actorId, fixture.Id, fixture.Position, isThermite)
                        elif isThermite then ThermiteStarted(actorId, fixture.Id, fixture.Position)
                        else Pe8Armed(actorId, fixture.Id, fixture.Position)
                    Map.add actorId updated soldiers,
                    Map.add fixture.Id { fixture with State = nextState } fixtures,
                    ev :: revEvents
            | _ -> soldiers, fixtures, revEvents
        | _ -> soldiers, fixtures, revEvents

    let private tryDetonateDormant
        (isHeadworksGateLocked: bool)
        (actorId: ActorId)
        (soldiers: Map<ActorId, SoldierState>)
        (fixtures: Map<NodeId, TacticalFixture>)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<NodeId, TacticalFixture> * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when soldier.Hp > 0 ->
            let nextFixtures, nextEvents =
                fixtures
                |> Map.fold
                    (fun (accFixtures, accEv) id fixture ->
                        match fixture.State with
                        | DormantPe8 ->
                            if isHeadworksGateLocked && ParishGarrison.isHeadworksFixtureId id then
                                Map.add id fixture accFixtures, HeadworksGateBlocked(actorId, id, fixture.Position) :: accEv
                            else
                                Map.add id { fixture with State = DelayArmed Sabotage.Pe8DelaySeconds } accFixtures,
                                Pe8Armed(actorId, id, fixture.Position) :: accEv
                        | DormantThermite ->
                            if isHeadworksGateLocked && ParishGarrison.isHeadworksFixtureId id then
                                Map.add id fixture accFixtures, HeadworksGateBlocked(actorId, id, fixture.Position) :: accEv
                            else
                                Map.add id { fixture with State = BurningThermite Sabotage.ThermiteBurnSeconds } accFixtures,
                                ThermiteStarted(actorId, id, fixture.Position) :: accEv
                        | _ -> Map.add id fixture accFixtures, accEv)
                    (Map.empty, revEvents)
            soldiers, nextFixtures, nextEvents
        | _ -> soldiers, fixtures, revEvents

    let private tick (dt: float32) (fixture: TacticalFixture) (revEvents: SimEvent list) : TacticalFixture * SimEvent list =
        match fixture.State with
        | DelayArmed remaining when dt > 0.0f ->
            let next = remaining - dt
            if next <= 0.0f then
                { fixture with State = DestroyedBlast }, FixtureDestroyed(fixture.Id, fixture.Position, true) :: revEvents
            else
                { fixture with State = DelayArmed next }, revEvents
        | BurningThermite remaining when dt > 0.0f ->
            let next = remaining - dt
            if next <= 0.0f then
                { fixture with State = DestroyedSilent }, FixtureDestroyed(fixture.Id, fixture.Position, false) :: revEvents
            else
                { fixture with State = BurningThermite next }, revEvents
        | _ -> fixture, revEvents

    /// Ticks fuses and burns armed before this step, then applies `pe8`, `thermite`, `dormant_*`, and `detonate_dormant` commands.
    /// Returns reversed events.
    let step
        (state: SimulationState)
        (commands: PlayerCommand list)
        (dt: float32)
        : SimulationState * SimEvent list =
        let hasPlant =
            commands
            |> List.exists (function
                | UseKitItemAt(_, key, _) ->
                    Loadout.isPe8KitKey key
                    || Loadout.isThermiteKitKey key
                    || Loadout.isDormantPe8KitKey key
                    || Loadout.isDormantThermiteKitKey key
                    || Loadout.isDetonateDormantKitKey key
                | UseKitItem(_, key) -> Loadout.isDetonateDormantKitKey key
                | _ -> false)
        let hasArmed =
            state.TacticalFixtures |> Map.exists (fun _ f -> match f.State with DelayArmed _ | BurningThermite _ -> true | _ -> false)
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
            let isHeadworksGateLocked =
                ParishIds.isParishSiteId state.SiteId && not state.ParishModifiers.IsHeadworksVulnerable
            let soldiers, fixtures, revEvents =
                commands
                |> List.fold
                    (fun (s, f, ev) command ->
                        match command with
                        | UseKitItemAt(actorId, key, target) when Loadout.isPe8KitKey key ->
                            tryStageOrArm TacticalFixtureKind.ExteriorPe8Target false false isHeadworksGateLocked actorId target s f ev
                        | UseKitItemAt(actorId, key, target) when Loadout.isThermiteKitKey key ->
                            tryStageOrArm TacticalFixtureKind.InteriorThermiteTarget true false isHeadworksGateLocked actorId target s f ev
                        | UseKitItemAt(actorId, key, target) when Loadout.isDormantPe8KitKey key ->
                            tryStageOrArm TacticalFixtureKind.ExteriorPe8Target false true isHeadworksGateLocked actorId target s f ev
                        | UseKitItemAt(actorId, key, target) when Loadout.isDormantThermiteKitKey key ->
                            tryStageOrArm TacticalFixtureKind.InteriorThermiteTarget true true isHeadworksGateLocked actorId target s f ev
                        | UseKitItem(actorId, key)
                        | UseKitItemAt(actorId, key, _) when Loadout.isDetonateDormantKitKey key ->
                            tryDetonateDormant isHeadworksGateLocked actorId s f ev
                        | _ -> s, f, ev)
                    (state.Soldiers, ticked, revTickEvents)
            { state with
                Soldiers = soldiers
                TacticalFixtures = fixtures
                IsRelayRigged = state.IsRelayRigged || (fixtures |> Map.exists (fun _ f -> isMastSabotaged f || isRackBurned f)) },
            revEvents


    let private canRespond (m: PatrolMemberState) : bool =
        m.Hp > 0
        && m.Posture <> EscapedOffMap
        && m.Posture <> RunningOffMap
        && m.Posture <> Routing
        && m.Posture <> FallingBack
        && m.Posture <> Engaging
        && m.Posture <> Investigating
        && m.Awareness < 1.0f
        && m.AlarmPhase = NoAlarm

    /// Post-step: a patrol member with a cone sightline to a burning or wrecked fixture alerts mates
    /// and enters SeekingRadioCover when QRF is still Dormant.
    let spotBurning (sightlines: Map<ActorId * ActorId, SightlineSample>) (state: SimulationState) : SimulationState =
        if state.Outcome <> InProgress || Map.isEmpty sightlines then
            state
        else
            let sightRange =
                Weather.effectiveSightRangeWithLight
                    state.Weather
                    (NightClock.dawnLightLevel state.NightMinutes)
                    state.MaxSightRange
            let seen =
                state.TacticalFixtures
                |> Map.toSeq
                |> Seq.map snd
                |> Seq.filter (fun f -> (match f.State with BurningThermite _ | DestroyedSilent -> true | _ -> false))
                |> Seq.tryPick (fun f ->
                    state.Patrol
                    |> Map.toSeq
                    |> Seq.tryPick (fun (pid, m) ->
                        if m.Hp <= 0 || m.Posture = EscapedOffMap || m.Posture = RunningOffMap || m.Posture = Routing then
                            None
                        else
                            match Map.tryFind (pid, ActorId(NodeId.value f.Id)) sightlines with
                            | Some sample when sample.HasLineOfSight && sample.Distance >= 0.0f ->
                                let band, _ = Ai.classifyVisionCone m.Position m.Facing f.Position sample.Distance sightRange
                                if band <> VisionConeBand.Blind then Some(pid, m, f.Position) else None
                            | _ -> None))
            match seen with
            | None -> state
            | Some(observerId, observer, pos) ->
                let investigate (m: PatrolMemberState) =
                    { m with
                        Posture = Investigating
                        Awareness = max m.Awareness Acoustics.DefaultInvestigateAwareness
                        Cover = None
                        Stance = SoldierStance.Standing
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = Some pos
                        InvestigateTarget = Some(pos, Acoustics.DefaultInvestigateDurationSeconds)
                        Facing = SimulationPresets.directionXZ m.Position pos m.Facing }
                let canStartRadio =
                    state.EnableQrfTimer && state.QrfWaveState = Dormant && state.QrfRemainingSeconds.IsNone
                let seekRadioCover (m: PatrolMemberState) =
                    { m with
                        Posture = Engaging
                        Awareness = max m.Awareness 1.0f
                        Cover = None
                        Stance = SoldierStance.Kneeling
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = None
                        InvestigateTarget = None
                        KnownThreatPosition = Some pos
                        Facing = SimulationPresets.directionXZ m.Position pos m.Facing
                        AlarmPhase = SeekingRadioCover(pos, None, 0.4f) }
                let patrol =
                    state.Patrol
                    |> Map.map (fun pid m ->
                        if not (canRespond m) then m
                        elif pid = observerId then
                            if canStartRadio then seekRadioCover m else investigate m
                        elif not m.IsQrfMember
                             && Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ observer.Position) <= Ai.MateAlertRadius then
                            investigate m
                        else m)
                { state with Patrol = patrol; SiteRadioConfirmRemainingSeconds = None }
