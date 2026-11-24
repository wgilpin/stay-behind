namespace StayBehind.Core

open System
open System.Collections.Generic

module internal InteropStepMapping =
    let private toCommandList (commands: IReadOnlyList<PlayerCommandDto>) : PlayerCommand list =
        if isNull commands then
            []
        else
            [ for i in 0 .. commands.Count - 1 do
                  let c = commands.[i]
                  match c.Kind with
                  | PlayerCommandKind.ThrowGrenade when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield ThrowGrenade(ActorId c.ActorId, c.Destination)
                  | PlayerCommandKind.UseKitItem when not (String.IsNullOrWhiteSpace c.ActorId) && not (String.IsNullOrWhiteSpace c.TargetId) ->
                      yield ClaymoreAim.toKitCommand (ActorId c.ActorId) c.TargetId c.Destination
                  | PlayerCommandKind.MoveSoldier ->
                      yield MoveSoldier(ActorId c.ActorId, c.Destination)
                  | PlayerCommandKind.AttackTarget when not (String.IsNullOrWhiteSpace c.TargetId) ->
                      yield OrderAttackTarget(ActorId c.ActorId, ActorId c.TargetId)
                  | PlayerCommandKind.CacheBergens when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield OrderCacheBergens(ActorId c.ActorId)
                  | PlayerCommandKind.RetrieveBergens when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield OrderRetrieveBergens(ActorId c.ActorId)
                  | PlayerCommandKind.Interact when not (String.IsNullOrWhiteSpace c.ActorId) && not (String.IsNullOrWhiteSpace c.TargetId) ->
                      yield OrderInteract(ActorId c.ActorId, NodeId c.TargetId)
                  | PlayerCommandKind.Revive when not (String.IsNullOrWhiteSpace c.ActorId) && not (String.IsNullOrWhiteSpace c.TargetId) ->
                      yield OrderReviveAlly(ActorId c.ActorId, ActorId c.TargetId)
                  | PlayerCommandKind.SetSprint when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      let enabled = String.Equals(c.TargetId, "true", StringComparison.OrdinalIgnoreCase)
                      yield SetSprint(ActorId c.ActorId, enabled)
                  | PlayerCommandKind.SetStance when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      match Enum.TryParse<SoldierStance>(c.TargetId, true) with
                      | true, stance when Enum.IsDefined(typeof<SoldierStance>, stance) ->
                          yield SetStance(ActorId c.ActorId, stance)
                      | _ -> ()
                  | PlayerCommandKind.PilotDrone when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield OrderPilotDrone(ActorId c.ActorId, c.Destination)
                  | PlayerCommandKind.GroundDrone ->
                      if String.IsNullOrWhiteSpace c.ActorId then
                          yield OrderGroundDrone None
                      else
                          yield OrderGroundDrone(Some(ActorId c.ActorId))
                  | PlayerCommandKind.SetWeather ->
                      match Enum.TryParse<WeatherCondition>(c.TargetId, true) with
                      | true, weather when Enum.IsDefined(typeof<WeatherCondition>, weather) ->
                          yield SetWeather weather
                      | _ -> ()
                  | PlayerCommandKind.SetSquadRoe ->
                      match Enum.TryParse<SquadRoe>(c.TargetId, true) with
                      | true, roe when Enum.IsDefined(typeof<SquadRoe>, roe) ->
                          yield SetSquadRoe roe
                      | _ -> ()
                  | PlayerCommandKind.Extract when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield OrderExtract(ActorId c.ActorId)
                  | PlayerCommandKind.Extract ->
                      yield OrderExtractSquad
                  | PlayerCommandKind.RetreatMapEdge when not (String.IsNullOrWhiteSpace c.ActorId) ->
                      yield OrderRetreatMapEdge(ActorId c.ActorId)
                  | PlayerCommandKind.RetreatMapEdge ->
                      yield OrderRetreatSquad
                  | _ -> () ]

    let private makeEventDto kind actorId targetId pos targetPos hit dmg remHp tier : SimEventDto =
        { Kind = kind
          ActorId = actorId
          TargetId = targetId
          Position = pos
          TargetPosition = targetPos
          Hit = hit
          Damage = dmg
          RemainingHp = remHp
          AcousticTier = tier }

    let private toSimEventDto (nextState: SimulationState) (ev: SimEvent) : SimEventDto =
        let tierForActor (actorId: ActorId) : AcousticTier =
            match Map.tryFind actorId nextState.Soldiers with
            | Some soldier -> Acoustics.tierForSoldier soldier
            | None -> AcousticTier.LoudUnsuppressed

        match ev with
        | SoldierArrived(actorId, pos) ->
            makeEventDto SimEventKind.SoldierArrived (ActorId.value actorId) "" pos Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | ShotFired(shooterId, targetId, shooterPos, targetPos, hit) ->
            makeEventDto SimEventKind.ShotFired (ActorId.value shooterId) (ActorId.value targetId) shooterPos targetPos hit 0 0 (tierForActor shooterId)
        | ActorDamaged(targetId, attackerId, damage, remainingHp, pos) ->
            makeEventDto SimEventKind.ActorDamaged (ActorId.value targetId) (ActorId.value attackerId) pos Vec3.zero true damage remainingHp (tierForActor attackerId)
        | ActorDowned(actorId, pos) ->
            makeEventDto SimEventKind.ActorDowned (ActorId.value actorId) "" pos Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | PatrolRouted ->
            makeEventDto SimEventKind.PatrolRouted "" "" Vec3.zero Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | SquadDefeated ->
            makeEventDto SimEventKind.SquadDefeated "" "" Vec3.zero Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | BergensCached(actorId, pos) ->
            makeEventDto SimEventKind.BergensCached (ActorId.value actorId) "" pos Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | BergensRetrieved(actorId, pos) ->
            makeEventDto SimEventKind.BergensRetrieved (ActorId.value actorId) "" pos Vec3.zero false 0 0 AcousticTier.LoudUnsuppressed
        | LootCollected(actorId, nodeId, collectedCount) ->
            makeEventDto SimEventKind.LootCollected (ActorId.value actorId) (NodeId.value nodeId) Vec3.zero Vec3.zero (collectedCount > 0) collectedCount 0 AcousticTier.LoudUnsuppressed
        | AllyRevived(rescuerId, allyId, restoredHp) ->
            makeEventDto SimEventKind.AllyRevived (ActorId.value rescuerId) (ActorId.value allyId) Vec3.zero Vec3.zero false 0 restoredHp AcousticTier.LoudUnsuppressed
        | SquadExtracted(extracted, lost) ->
            let tier = SortieResolution.classifyExtractionTier nextState
            let isMissionComplete = tier = SortieExtractionTier.MissionComplete
            let acousticTier =
                if isMissionComplete then AcousticTier.LoudUnsuppressed else AcousticTier.MeleeSilent
            makeEventDto SimEventKind.SquadExtracted (String.Join(",", extracted |> List.map ActorId.value)) (String.Join(",", lost |> List.map ActorId.value)) Vec3.zero (Vec3.create (float32 (int tier)) 0.0f 0.0f) isMissionComplete extracted.Length lost.Length acousticTier
        | SquadRetreatedMapEdge(retreated, lost) ->
            makeEventDto SimEventKind.SquadRetreatedMapEdge (String.Join(",", retreated |> List.map ActorId.value)) (String.Join(",", lost |> List.map ActorId.value)) Vec3.zero Vec3.zero true retreated.Length lost.Length AcousticTier.LoudUnsuppressed
        | RunnerEscaped(actorId, pos) ->
            makeEventDto SimEventKind.RunnerEscaped (ActorId.value actorId) String.Empty pos nextState.PatrolRetreatExit true 0 0 AcousticTier.LoudUnsuppressed
        | QrfTriggered durationSeconds ->
            let rounded = int (MathF.Round(durationSeconds))
            makeEventDto SimEventKind.QrfTriggered "" "" Vec3.zero Vec3.zero true rounded rounded AcousticTier.LoudUnsuppressed
        | QrfWaveSpawned(waveIndex, spawnedCount, entryPos) ->
            makeEventDto SimEventKind.QrfWaveSpawned $"patrol-qrf-w{waveIndex}" "" entryPos entryPos true waveIndex spawnedCount AcousticTier.LoudUnsuppressed
        | SquadScatteredByQrf(scattered, lost) ->
            makeEventDto SimEventKind.SquadScatteredByQrf (String.Join(",", scattered |> List.map ActorId.value)) (String.Join(",", lost |> List.map ActorId.value)) Vec3.zero Vec3.zero true scattered.Length lost.Length AcousticTier.LoudUnsuppressed
        | RelayRigged(actorId, nodeId) ->
            let pos =
                match Map.tryFind nodeId nextState.LootNodes with
                | Some node -> node.Position
                | None -> Vec3.zero
            makeEventDto SimEventKind.RelayRigged (ActorId.value actorId) (NodeId.value nodeId) pos pos true 0 0 AcousticTier.LoudUnsuppressed
        | GrenadeThrown(grenadeId, throwerId, origin, target) ->
            makeEventDto SimEventKind.GrenadeThrown (ActorId.value throwerId) (grenadeId.ToString()) origin target true grenadeId 0 AcousticTier.LoudUnsuppressed
        | GrenadeDetonated(grenadeId, throwerId, pos) ->
            makeEventDto SimEventKind.GrenadeDetonated (ActorId.value throwerId) (grenadeId.ToString()) pos pos true grenadeId 0 AcousticTier.LoudUnsuppressed
        | CorpseDiscovered(observerId, corpseNodeId, pos) ->
            makeEventDto SimEventKind.CorpseDiscovered (ActorId.value observerId) (NodeId.value corpseNodeId) pos pos true 0 0 AcousticTier.LoudUnsuppressed
        | CheckInMissed(corpseNodeId, postAnchor) ->
            makeEventDto SimEventKind.CheckInMissed "" (NodeId.value corpseNodeId) postAnchor postAnchor true 0 0 AcousticTier.LoudUnsuppressed
        | BreachOpened(actorId, nodeId, pos) ->
            makeEventDto SimEventKind.BreachOpened (ActorId.value actorId) (NodeId.value nodeId) pos pos true 0 0 AcousticTier.MeleeSilent
        | SmokeThrown(cloudId, throwerId, origin, target) ->
            makeEventDto SimEventKind.SmokeThrown (ActorId.value throwerId) (cloudId.ToString()) origin target true cloudId 0 AcousticTier.MeleeSilent
        | SmokeDissipated(cloudId, pos) ->
            makeEventDto SimEventKind.SmokeDissipated "" (cloudId.ToString()) pos pos true cloudId 0 AcousticTier.MeleeSilent
        | ClaymoreEmplaced(mineId, ownerId, pos, facing, _) ->
            makeEventDto SimEventKind.ClaymoreEmplaced (ActorId.value ownerId) (mineId.ToString()) pos facing true mineId 0 AcousticTier.MeleeSilent
        | ClaymoreDetonated(mineId, ownerId, pos) ->
            makeEventDto SimEventKind.ClaymoreDetonated (ActorId.value ownerId) (mineId.ToString()) pos pos true mineId 0 AcousticTier.LoudUnsuppressed
        | Pe8Armed _
        | ThermiteStarted _
        | FixtureDestroyed _
        | HeadworksGateBlocked _
        | DormantChargeStaged _ -> InteropFixtureMapping.toSabotageEventDto ev
        | RadioCallStarted(actorId, pos) ->
            makeEventDto SimEventKind.RadioCallStarted (ActorId.value actorId) "" pos pos true 0 0 AcousticTier.LoudUnsuppressed

    let PreviewCommands (state: SimulationState) (commands: IReadOnlyList<PlayerCommandDto>) : SimulationSnapshotDto =
        let cmdList = toCommandList commands
        let nextState, _ =
            Simulation.step
                state
                { DeltaSeconds = 0.0f
                  Commands = cmdList
                  Sensors =
                    { NavSteer = Map.empty
                      Sightlines = Map.empty
                      AdjacentCover = Map.empty
                      NearbyCover = Map.empty } }

        InteropSnapshotMapping.ToSnapshot nextState

    let Step
        (state: SimulationState)
        (deltaSeconds: float32)
        (commands: IReadOnlyList<PlayerCommandDto>)
        (sensors: SensorSnapshotDto)
        : StepResultDto =
        let cmdList = toCommandList commands

        let navMap =
            if isNull (box sensors) then
                Map.empty
            else
                sensors.NavSteers
                |> Array.fold (fun acc entry -> Map.add (ActorId entry.ActorId) entry.Steer acc) Map.empty

        let sightlineMap =
            if isNull (box sensors) then
                Map.empty
            else
                sensors.Sightlines
                |> Array.fold
                    (fun acc entry ->
                        Map.add
                            (ActorId entry.ObserverId, ActorId entry.TargetId)
                            { HasLineOfSight = entry.HasLineOfSight
                              TargetCover = entry.TargetCover
                              Distance = entry.Distance }
                            acc)
                    Map.empty

        let coverMap =
            if isNull (box sensors) then
                Map.empty
            else
                sensors.AdjacentCover
                |> Array.fold
                    (fun acc entry ->
                        if entry.Grade = CoverGrade.None then
                            acc
                        else
                            Map.add
                                (ActorId entry.ActorId)
                                { Grade = entry.Grade
                                  Normal = Vec3.normalize (Vec3.flattenXZ entry.Normal) }
                                acc)
                    Map.empty

        let nearbyCoverMap =
            if isNull (box sensors) then
                Map.empty
            else
                sensors.NearbyCover
                |> Array.fold
                    (fun acc entry ->
                        if entry.Grade = CoverGrade.None || String.IsNullOrWhiteSpace entry.ActorId then
                            acc
                        else
                            Map.add
                                (ActorId entry.ActorId)
                                (entry.Position,
                                 { Grade = entry.Grade
                                   Normal = Vec3.normalize (Vec3.flattenXZ entry.Normal) })
                                acc)
                    Map.empty

        let nextState, events =
            Simulation.step
                state
                { DeltaSeconds = deltaSeconds
                  Commands = cmdList
                  Sensors =
                    { NavSteer = navMap
                      Sightlines = sightlineMap
                      AdjacentCover = coverMap
                      NearbyCover = nearbyCoverMap } }

        let eventDtos =
            events
            |> List.map (toSimEventDto nextState)
            |> List.toArray

        StepResultDto(nextState, InteropSnapshotMapping.ToSnapshot nextState, eventDtos)
