namespace StayBehind.Core

open System

/// Shared parish garrison reserve, sabotage multipliers, and HQ collapse rules.
module ParishGarrison =
    let CommsSabotageQrfDelaySeconds = 35.0f
    let FuelSabotageWaveSize = 4
    let DefaultParishWaveSize = 8
    let FuelSabotageMoveScale = 0.7f
    let HqCollapseTroopPenalty = 10

    let private FuelFixtureIds =
        [| "garrison-fuel-depot"; "farm-vehicle" |]

    let private HqFixtureIds =
        [| "garrison-hq-dump"; "headworks-core" |]

    let matchesFixtureId (expectedLocalId: string) (nodeId: NodeId) : bool =
        let raw = NodeId.value nodeId
        String.Equals(raw, expectedLocalId, StringComparison.OrdinalIgnoreCase)
        || match ParishIds.trySplitNamespacedNodeId nodeId with
           | Some(_, localId) -> String.Equals(localId, expectedLocalId, StringComparison.OrdinalIgnoreCase)
           | None -> false

    let matchesAnyLocalId (expectedIds: string[]) (nodeId: NodeId) : bool =
        expectedIds |> Array.exists (fun expected -> matchesFixtureId expected nodeId)

    let isHeadworksFixtureId (nodeId: NodeId) : bool =
        matchesAnyLocalId HqFixtureIds nodeId

    let isWreckedState (fstate: TacticalFixtureState) : bool =
        match fstate with
        | DestroyedSilent
        | DestroyedBlast -> true
        | _ -> false

    let hasWreckedHqFixtureState (fixtureStates: Map<NodeId, TacticalFixtureState>) : bool =
        fixtureStates |> Map.exists (fun id s -> isHeadworksFixtureId id && isWreckedState s)

    let isCommsSabotagedState (nodeId: NodeId) (fstate: TacticalFixtureState) : bool =
        if matchesFixtureId Sabotage.RelayMastPe8FixtureId nodeId then
            match fstate with
            | DelayArmed _
            | DestroyedBlast
            | DestroyedSilent -> true
            | _ -> false
        elif matchesFixtureId Sabotage.RelayRackThermiteFixtureId nodeId then
            match fstate with
            | BurningThermite _
            | DestroyedSilent
            | DestroyedBlast -> true
            | _ -> false
        elif matchesFixtureId (NodeId.value Logistics.CommsRelayNodeId) nodeId then
            match fstate with
            | DelayArmed _
            | BurningThermite _
            | DestroyedSilent
            | DestroyedBlast -> true
            | _ -> false
        else
            false

    let hasCommsFixtureSabotaged (fixtures: Map<NodeId, TacticalFixture>) : bool =
        fixtures |> Map.exists (fun id f -> isCommsSabotagedState id f.State)

    let hasWreckedFuelFixture (fixtures: Map<NodeId, TacticalFixture>) : bool =
        fixtures |> Map.exists (fun id f -> matchesAnyLocalId FuelFixtureIds id && isWreckedState f.State)

    let hasWreckedHqFixture (fixtures: Map<NodeId, TacticalFixture>) : bool =
        fixtures |> Map.exists (fun id f -> matchesAnyLocalId HqFixtureIds id && isWreckedState f.State)

    let isRelaySabotaged (state: SimulationState) : bool =
        state.IsRelaySabotaged
        || state.IsRelayRigged
        || hasCommsFixtureSabotaged state.TacticalFixtures

    let isFuelSabotaged (state: SimulationState) : bool =
        state.IsFuelSabotaged || hasWreckedFuelFixture state.TacticalFixtures

    let isGarrisonHqSabotaged (state: SimulationState) : bool =
        state.IsGarrisonHqSabotaged || hasWreckedHqFixture state.TacticalFixtures

    let qrfMusterBaseSeconds (state: SimulationState) : float32 =
        let baseSeconds =
            if state.QrfTriggerDurationSeconds <= 0.0f
               || abs (state.QrfTriggerDurationSeconds - SimulationPresets.DefaultQrfDurationSeconds) < 0.01f then
                ParishIds.ParishBaseQrfSeconds
            else
                max 1.0f state.QrfTriggerDurationSeconds
        baseSeconds + (if isRelaySabotaged state then CommsSabotageQrfDelaySeconds else 0.0f)

    let waveDesiredCount (state: SimulationState) : int =
        if isFuelSabotaged state then FuelSabotageWaveSize else DefaultParishWaveSize

    let qrfPursuerMoveScale (state: SimulationState) : float32 =
        if ParishIds.isParishSiteId state.SiteId && isFuelSabotaged state then FuelSabotageMoveScale else 1.0f

    let cappedWaveSpawnCount (state: SimulationState) (desiredCount: int) (capacity: int) : int =
        let reserveCap =
            if ParishIds.isParishSiteId state.SiteId then
                max 0 state.RemainingGarrisonReserve
            else
                Int32.MaxValue
        min desiredCount (min capacity reserveCap)

    let deductWaveSpawnFromReserve (state: SimulationState) (spawnedCount: int) : int =
        if ParishIds.isParishSiteId state.SiteId && state.RemainingGarrisonReserve <> Int32.MaxValue then
            max 0 (state.RemainingGarrisonReserve - max 0 spawnedCount)
        else
            state.RemainingGarrisonReserve

    let filterEligibleSpawnsForSortie
        (parish: ParishSectorState)
        (spawns: PatrolSpawnConfig list)
        : PatrolSpawnConfig list =
        let countByPrefix (ids: seq<ActorId>) =
            ids
            |> Seq.choose (fun id -> ParishIds.tryInstancePrefix (ActorId.value id))
            |> Seq.countBy id
            |> Map.ofSeq

        let killedCountByPoi = countByPrefix parish.KilledPatrolIdsTonight
        let directMatchCountByPoi =
            spawns
            |> Seq.choose (fun s -> if Set.contains s.Id parish.KilledPatrolIdsTonight then Some s.Id else None)
            |> countByPrefix

        let mutable extraSkipsRemaining =
            killedCountByPoi
            |> Map.map (fun prefix totalKilled ->
                let direct = Map.tryFind prefix directMatchCountByPoi |> Option.defaultValue 0
                max 0 (totalKilled - direct))

        spawns
        |> List.filter (fun spawn ->
            let prefixOpt = ParishIds.tryInstancePrefix (ActorId.value spawn.Id)
            let isClearedPoi =
                match prefixOpt with
                | Some prefix -> Set.contains prefix parish.ClearedPoiIdsTonight
                | None -> false
            if isClearedPoi || Set.contains spawn.Id parish.KilledPatrolIdsTonight then
                false
            else
                match prefixOpt with
                | Some prefix ->
                    let rem = Map.tryFind prefix extraSkipsRemaining |> Option.defaultValue 0
                    if rem > 0 then
                        extraSkipsRemaining <- Map.add prefix (rem - 1) extraSkipsRemaining
                        false
                    else
                        true
                | None -> true)

    let deploySentriesForSortie
        (parishOpt: ParishSectorState option)
        (spawns: PatrolSpawnConfig list)
        : PatrolSpawnConfig list * int =
        match parishOpt with
        | Some parish ->
            let available = max 0 parish.GarrisonReserve
            let eligible = filterEligibleSpawnsForSortie parish spawns
            let deployed = eligible |> List.truncate available
            deployed, max 0 (available - deployed.Length)
        | None ->
            spawns, Int32.MaxValue

    let resolveAlertedPoiPrefixesForSortie (raid: SimulationState) : Set<string> option =
        let alarmSounded =
            raid.QrfWaveState <> Dormant
            || raid.QrfRemainingSeconds.IsSome
            || raid.QrfWaveCount > 0
        if not alarmSounded then
            None
        else
            let prefixedPatrol =
                raid.Patrol
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.IsQrfMember then
                        None
                    else
                        ParishIds.tryInstancePrefix (ActorId.value id)
                        |> Option.map (fun prefix -> prefix, m))
            let alertedPrefixes =
                prefixedPatrol
                |> List.choose (fun (prefix, m) ->
                    if m.Hp <= 0 || m.Awareness >= 1.0f || m.Posture = Engaging || m.AlarmPhase <> NoAlarm then
                        Some prefix
                    else
                        None)
                |> Set.ofList
            match raid.QrfDispatchOrigin with
            | Some origin ->
                let nearestPrefix =
                    prefixedPatrol
                    |> List.sortBy (fun (_, m) -> Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ origin))
                    |> List.tryHead
                    |> Option.map fst
                match nearestPrefix with
                | Some prefix -> Some(Set.singleton prefix)
                | None -> Some alertedPrefixes
            | None ->
                Some alertedPrefixes

    let newlyBlastedPoiPrefixes
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        : Set<string> =
        let isNewlyBlasted id =
            let inFolded = Map.tryFind id foldedFixtureStates = Some TacticalFixtureState.DestroyedBlast
            let inRaid =
                match Map.tryFind id raid.TacticalFixtures with
                | Some f -> match f.State with TacticalFixtureState.DestroyedBlast | TacticalFixtureState.DelayArmed _ -> true | _ -> false
                | None -> false
            (inFolded || inRaid) && Map.tryFind id parish.FixtureStates <> Some TacticalFixtureState.DestroyedBlast
        Seq.append (Map.keys raid.TacticalFixtures) (Map.keys foldedFixtureStates)
        |> Seq.distinct
        |> Seq.choose (fun id -> if isNewlyBlasted id then ParishIds.trySplitNamespacedNodeId id |> Option.map fst else None)
        |> Set.ofSeq

    let foldTonightPatrolAttrition
        (parish: ParishSectorState)
        (raid: SimulationState)
        (isUntouchedScrub: bool)
        : Set<ActorId> * Set<string> =
        if raid.Outcome = InProgress || isUntouchedScrub then
            parish.KilledPatrolIdsTonight, parish.ClearedPoiIdsTonight
        else
            let alertedPoisOpt = resolveAlertedPoiPrefixesForSortie raid
            let isAlertedPrefix prefixOpt =
                match alertedPoisOpt, prefixOpt with
                | Some alertedPois, Some prefix -> Set.contains prefix alertedPois
                | _ -> false

            let baseKilled =
                match alertedPoisOpt with
                | Some alertedPois ->
                    parish.KilledPatrolIdsTonight
                    |> Set.filter (fun id ->
                        match ParishIds.tryInstancePrefix (ActorId.value id) with
                        | Some prefix -> not (Set.contains prefix alertedPois)
                        | None -> true)
                | None -> parish.KilledPatrolIdsTonight

            let baseCleared =
                match alertedPoisOpt with
                | Some alertedPois -> Set.difference parish.ClearedPoiIdsTonight alertedPois
                | None -> parish.ClearedPoiIdsTonight

            let killedTonight =
                raid.Patrol
                |> Map.fold
                    (fun acc id m ->
                        let prefixOpt = ParishIds.tryInstancePrefix (ActorId.value id)
                        if not m.IsQrfMember && m.Hp <= 0 && not (isAlertedPrefix prefixOpt) then
                            Set.add id acc
                        else
                            acc)
                    baseKilled
            let poiCounts =
                raid.Patrol
                |> Map.fold
                    (fun acc id m ->
                        if m.IsQrfMember then
                            acc
                        else
                            match ParishIds.tryInstancePrefix (ActorId.value id) with
                            | Some prefix when not (isAlertedPrefix (Some prefix)) ->
                                let living, dead = Map.tryFind prefix acc |> Option.defaultValue (0, 0)
                                let nextCounts = if m.Hp > 0 then living + 1, dead else living, dead + 1
                                Map.add prefix nextCounts acc
                            | _ -> acc)
                    Map.empty
            let clearedPois =
                poiCounts
                |> Map.fold
                    (fun acc prefix (living, dead) ->
                        if living = 0 && dead > 0 then Set.add prefix acc else acc)
                    baseCleared
            killedTonight, clearedPois

    let syncSabotageAndHqCollapse (state: SimulationState) : SimulationState =
        let nextRelay = isRelaySabotaged state
        let nextFuel = isFuelSabotaged state
        let hqWrecked = hasWreckedHqFixture state.TacticalFixtures
        let nextHq, nextReserve =
            if not state.IsGarrisonHqSabotaged && hqWrecked then
                let updatedReserve =
                    if state.RemainingGarrisonReserve = Int32.MaxValue then
                        Int32.MaxValue
                    else
                        max 0 (state.RemainingGarrisonReserve - HqCollapseTroopPenalty)
                true, updatedReserve
            else
                state.IsGarrisonHqSabotaged, state.RemainingGarrisonReserve
        if nextRelay = state.IsRelaySabotaged
           && nextFuel = state.IsFuelSabotaged
           && nextHq = state.IsGarrisonHqSabotaged
           && nextReserve = state.RemainingGarrisonReserve then
            state
        else
            { state with
                IsRelaySabotaged = nextRelay
                IsFuelSabotaged = nextFuel
                IsGarrisonHqSabotaged = nextHq
                RemainingGarrisonReserve = nextReserve }

    let isPrimaryCommsSabotagedInRaid (raid: SimulationState) : bool =
        raid.IsRelayRigged
        || (raid.TacticalFixtures
            |> Map.exists (fun id f ->
                match f.State with
                | DelayArmed _ | DestroyedBlast when matchesFixtureId Sabotage.RelayMastPe8FixtureId id -> true
                | BurningThermite _ | DestroyedSilent when matchesFixtureId Sabotage.RelayRackThermiteFixtureId id -> true
                | _ -> false))

    let private restoredAlertedAbortKills
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        : int =
        let isSloppyAbort =
            match raid.Outcome with
            | RetreatedMapEdge _ | ScatteredByQrf _ | Defeat -> true
            | Victory(extracted, _) -> List.isEmpty extracted
            | InProgress -> false
        if not isSloppyAbort then 0
        else
            let qrfPois = resolveAlertedPoiPrefixesForSortie raid |> Option.defaultValue Set.empty
            let blastPois = newlyBlastedPoiPrefixes parish raid foldedFixtureStates
            let patrolAlertPois =
                raid.Patrol |> Map.toSeq |> Seq.choose (fun (id, m) ->
                    if not m.IsQrfMember && (m.Awareness >= 1.0f || m.Posture = Engaging || m.AlarmPhase <> NoAlarm) then
                        ParishIds.tryInstancePrefix (ActorId.value id)
                    else None) |> Set.ofSeq
            let alertedPois = Set.unionMany [ qrfPois; blastPois; patrolAlertPois ]
            if Set.isEmpty alertedPois then 0
            else
                raid.Patrol |> Map.toSeq |> Seq.sumBy (fun (id, m) ->
                    if not m.IsQrfMember && m.Hp <= 0 then
                        match ParishIds.tryInstancePrefix (ActorId.value id) with
                        | Some p when Set.contains p alertedPois -> 1
                        | _ -> 0
                    else 0)

    let foldGarrisonAfterRaid
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        (isUntouchedScrub: bool)
        : int * bool * bool * bool =
        let nextRelay =
            parish.IsRelaySabotaged
            || isPrimaryCommsSabotagedInRaid raid
            || raid.IsRelaySabotaged
            || hasCommsFixtureSabotaged raid.TacticalFixtures
            || (foldedFixtureStates |> Map.exists isCommsSabotagedState)
        let nextFuel =
            parish.IsFuelSabotaged
            || raid.IsFuelSabotaged
            || hasWreckedFuelFixture raid.TacticalFixtures
            || (foldedFixtureStates |> Map.exists (fun id s -> matchesAnyLocalId FuelFixtureIds id && isWreckedState s))
        let nextHq =
            parish.IsGarrisonHqSabotaged
            || raid.IsGarrisonHqSabotaged
            || hasWreckedHqFixture raid.TacticalFixtures
            || (foldedFixtureStates |> Map.exists (fun id s -> matchesAnyLocalId HqFixtureIds id && isWreckedState s))

        let nextReserve =
            if raid.Outcome = InProgress || isUntouchedScrub then
                parish.GarrisonReserve
            else
                let livingMapEnemies =
                    raid.Patrol |> Map.toSeq |> Seq.sumBy (fun (_, m) -> if m.Hp > 0 then 1 else 0)
                let deadMapEnemies =
                    raid.Patrol |> Map.toSeq |> Seq.sumBy (fun (_, m) -> if m.Hp <= 0 then 1 else 0)
                let remainingReserve =
                    if raid.RemainingGarrisonReserve = Int32.MaxValue then
                        max 0 (parish.GarrisonReserve - raid.Patrol.Count)
                    else
                        max 0 raid.RemainingGarrisonReserve
                let baseReturnedBeforeGuard = max 0 (remainingReserve + livingMapEnemies)
                let restoredKills = restoredAlertedAbortKills parish raid foldedFixtureStates
                let baseReturned = min parish.GarrisonReserve (baseReturnedBeforeGuard + restoredKills)
                let hqPenalty =
                    if not parish.IsGarrisonHqSabotaged && nextHq then
                        if not raid.IsGarrisonHqSabotaged then
                            HqCollapseTroopPenalty
                        else
                            let alreadyDeducted = max 0 ((parish.GarrisonReserve - deadMapEnemies) - baseReturnedBeforeGuard)
                            max 0 (HqCollapseTroopPenalty - alreadyDeducted)
                    else
                        0
                max 0 (baseReturned - hqPenalty)
        nextReserve, nextRelay, nextFuel, nextHq
