namespace StayBehind.Core

open System

module SortieResolution =
    let ScrubSortieKitKey = "sortie:scrub"

    let isScrubSortieKey (itemKey: string) : bool =
        not (String.IsNullOrWhiteSpace itemKey)
        && String.Equals(itemKey.Trim(), ScrubSortieKitKey, StringComparison.OrdinalIgnoreCase)

    let hasWoodlandBase (baseEntrance: BaseEntranceZone option) : bool =
        match baseEntrance with
        | Some z -> z.IsWoodland && z.Radius > 0.0f
        | None -> false

    let private isLocalFixtureId (expected: string) (nodeId: NodeId) : bool =
        let raw = NodeId.value nodeId
        raw = expected
        || match ParishIds.trySplitNamespacedNodeId nodeId with
           | Some(_, localId) -> localId = expected
           | None -> false

    let isPrimarySabotageComplete (state: SimulationState) : bool =
        state.IsRelayRigged
        || (state.TacticalFixtures
            |> Map.exists (fun id f ->
                match f.State with
                | DelayArmed _ | DestroyedBlast when isLocalFixtureId Sabotage.RelayMastPe8FixtureId id -> true
                | BurningThermite _ | DestroyedSilent when isLocalFixtureId Sabotage.RelayRackThermiteFixtureId id -> true
                | _ -> false))

    let isUntouchedSortie (state: SimulationState) : bool =
        not state.HasSortieActivity
        && not (isPrimarySabotageComplete state)
        && not state.IsPatrolRouted
        && state.QrfRemainingSeconds.IsNone
        && state.QrfWaveState = Dormant
        && state.QrfWaveCount = 0
        && state.SiteRadioConfirmRemainingSeconds.IsNone
        && state.AmbushAlertElapsedSeconds.IsNone
        && List.isEmpty state.EscapedRunnerIds
        && state.LootedMedsIntoKits = 0
        && state.BergenCache = Uncached
        && List.isEmpty state.CachedBergenLoot
        && List.isEmpty state.ActiveGrenades
        && List.isEmpty state.ActiveSmokeClouds
        && List.isEmpty state.EmplacedClaymores
        && (state.Soldiers
            |> Map.forall (fun id s ->
                s.Hp > 0
                && s.Hp = (Map.tryFind id state.StartingSoldierHp |> Option.defaultValue s.Hp)
                && List.isEmpty s.CarriedBergenLoot
                && s.ActiveInteraction.IsNone))
        && ((state.Soldiers
             |> Map.toList
             |> List.choose (fun (_, s) -> s.PocketItem)
             |> Logistics.sumBundlesToStock) = state.CarriedInPocketSupplies)
        && (state.Patrol
            |> Map.forall (fun _ m ->
                m.Hp > 0
                && m.Awareness <= 0.001f
                && m.Posture = Patrolling
                && not m.IsQrfMember))
        && (state.LootNodes |> Map.forall (fun _ n -> n.Kind <> LootNodeKind.Corpse))
        && (state.TacticalFixtures
            |> Map.forall (fun _ f ->
                match f.Kind, f.State with
                | (TacticalFixtureKind.WireFenceBreach | TacticalFixtureKind.LockedDoorBreach), TacticalFixtureState.Locked -> true
                | (TacticalFixtureKind.ExteriorPe8Target | TacticalFixtureKind.InteriorThermiteTarget), TacticalFixtureState.Intact -> true
                | _ -> false))
        && (match state.Drone with
            | None -> true
            | Some d ->
                d.FlightMode = DroneFlightMode.Grounded
                && MathF.Abs(d.Battery - state.StartingDroneBattery) <= 0.01f)

    let canScrubSortie (state: SimulationState) : bool =
        state.Outcome = InProgress
        && state.AllowOpenExtraction
        && hasWoodlandBase state.BaseEntrance
        && isUntouchedSortie state

    let classifyExtractionTier (state: SimulationState) : SortieExtractionTier =
        if isPrimarySabotageComplete state || (not state.AllowOpenExtraction && state.IsPatrolRouted) then
            SortieExtractionTier.MissionComplete
        elif state.IsSortieScrubbed || isUntouchedSortie state then
            SortieExtractionTier.SortieScrubbed
        else
            SortieExtractionTier.WithdrawnToHideout

    let applyScrubCommand (state: SimulationState) (commands: PlayerCommand list) : SimulationState =
        let requested =
            commands
            |> List.exists (function
                | UseKitItem(_, key) -> isScrubSortieKey key
                | _ -> false)

        if not requested || not (canScrubSortie state) then
            state
        else
            let nextSoldiers =
                state.Soldiers
                |> Map.map (fun _ s ->
                    if s.Hp > 0 then
                        { s with
                            ActiveOrder = Extract
                            Stance = SoldierStance.Standing
                            IsSprinting = true
                            Cover = None
                            ActiveInteraction = None }
                    else
                        s)

            { state with
                IsSortieScrubbed = true
                Soldiers = nextSoldiers }

    let private isMaterialSortieEvent (ev: SimEvent) : bool =
        match ev with
        | SoldierArrived _
        | SquadExtracted _
        | SquadRetreatedMapEdge _
        | SmokeDissipated _ -> false
        | ShotFired _
        | ActorDamaged _
        | ActorDowned _
        | PatrolRouted
        | SquadDefeated
        | BergensCached _
        | BergensRetrieved _
        | LootCollected _
        | AllyRevived _
        | RunnerEscaped _
        | QrfTriggered _
        | QrfWaveSpawned _
        | SquadScatteredByQrf _
        | RelayRigged _
        | GrenadeThrown _
        | GrenadeDetonated _
        | CorpseDiscovered _
        | CheckInMissed _
        | BreachOpened _
        | SmokeThrown _
        | ClaymoreEmplaced _
        | ClaymoreDetonated _
        | Pe8Armed _
        | ThermiteStarted _
        | FixtureDestroyed _ -> true

    let finalizeStepActivity (state: SimulationState) (events: SimEvent list) : SimulationState =
        let nextHasActivity = state.HasSortieActivity || List.exists isMaterialSortieEvent events
        let stateWithActivity = { state with HasSortieActivity = nextHasActivity }
        let nextIsScrubbed = state.IsSortieScrubbed && isUntouchedSortie stateWithActivity
        { stateWithActivity with IsSortieScrubbed = nextIsScrubbed }
