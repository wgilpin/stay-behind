namespace StayBehind.Core

open System
open System.Collections.Generic

module internal InteropSnapshotMapping =
    let toSupplyBundleDto (bundle: SupplyBundle) : SupplyBundleDto =
        { Kind = bundle.Kind
          WeightClass = Logistics.classifyWeight bundle.Kind
          Quantity = bundle.Quantity }

    let toLootNodeSnapshotDto (node: LootNode) : LootNodeSnapshotDto =
        { Id = NodeId.value node.Id
          Kind = node.Kind
          Position = node.Position
          Label = node.Label
          Contents = node.Contents |> List.map toSupplyBundleDto |> List.toArray
          SearchDurationSeconds = node.SearchDurationSeconds
          IsCorpseDiscovered = node.IsCorpseDiscovered
          CheckInRemainingSeconds = node.CheckInRemainingSeconds |> Option.map (max 0.0f) |> Option.defaultValue 0.0f }

    let toTacticalFixtureSnapshotDto (fixture: TacticalFixture) : TacticalFixtureSnapshotDto =
        let stateKind, isLocked, isOpen, timerRem =
            match fixture.State with
            | TacticalFixtureState.Locked -> TacticalFixtureStateKind.Locked, true, false, 0.0f
            | TacticalFixtureState.Open -> TacticalFixtureStateKind.Open, false, true, 0.0f
            | TacticalFixtureState.Intact -> TacticalFixtureStateKind.Intact, false, false, 0.0f
            | TacticalFixtureState.DelayArmed rem -> TacticalFixtureStateKind.DelayArmed, false, false, max 0.0f rem
            | TacticalFixtureState.BurningThermite rem -> TacticalFixtureStateKind.BurningThermite, false, false, max 0.0f rem
            | TacticalFixtureState.DestroyedSilent -> TacticalFixtureStateKind.DestroyedSilent, false, false, 0.0f
            | TacticalFixtureState.DestroyedBlast -> TacticalFixtureStateKind.DestroyedBlast, false, false, 0.0f
        { Id = NodeId.value fixture.Id
          Kind = fixture.Kind
          Position = fixture.Position
          Label = fixture.Label
          State = stateKind
          RequiredTool = Sabotage.requiredEntryTool fixture.Kind
          IsLocked = isLocked
          IsOpen = isOpen
          TimerRemainingSeconds = timerRem }

    let ToSnapshot (state: SimulationState) : SimulationSnapshotDto =
        let soldiers =
            state.Soldiers
            |> Map.toSeq
            |> Seq.map (fun (_, soldier) ->
                let orderKind, moveTarget, attackTargetId, reviveTargetId, interactTargetId =
                    match soldier.ActiveOrder with
                    | Hold -> OrderKind.Hold, Vec3.zero, "", "", ""
                    | MoveTo dest -> OrderKind.MoveTo, dest, "", "", ""
                    | AttackTarget targetId -> OrderKind.AttackTarget, Vec3.zero, ActorId.value targetId, "", ""
                    | ReviveAlly allyId -> OrderKind.ReviveAlly, Vec3.zero, "", ActorId.value allyId, ""
                    | CacheBergens -> OrderKind.CacheBergens, Vec3.zero, "", "", ""
                    | PilotDrone dest -> OrderKind.PilotDrone, dest, "", "", ""
                    | Extract -> OrderKind.Extract, Vec3.zero, "", "", ""
                    | Interact nodeId -> OrderKind.Interact, Vec3.zero, "", "", NodeId.value nodeId
                    | RetreatMapEdge -> OrderKind.RetreatMapEdge, Vec3.zero, "", "", ""

                let isSearching, isRigging, isBreaching, activeNodeId, remainingSec, durationSec =
                    match soldier.ActiveInteraction with
                    | Some(Searching(nodeId, rem, total)) -> true, false, false, NodeId.value nodeId, rem, total
                    | Some(RiggingRelay(nodeId, rem, total)) -> false, true, false, NodeId.value nodeId, rem, total
                    | Some(Breaching(nodeId, rem, total)) -> false, false, true, NodeId.value nodeId, rem, total
                    | None -> false, false, false, "", 0.0f, 0.0f

                let hasPocketItem, pocketItemDto =
                    match soldier.PocketItem with
                    | Some item -> true, toSupplyBundleDto item
                    | None -> false, SupplyBundleDto.Empty

                let carriedLootDtos =
                    soldier.CarriedBergenLoot
                    |> List.map toSupplyBundleDto
                    |> List.toArray

                let coverGrade, coverNormal =
                    match soldier.Cover with
                    | Some slot when slot.Grade <> CoverGrade.None -> slot.Grade, slot.Normal
                    | _ -> CoverGrade.None, Vec3.zero

                { Id = ActorId.value soldier.Id
                  Position = soldier.Position
                  Hp = soldier.Hp
                  RevivedCap = soldier.RevivedCap
                  HpRatio = Combat.hpRatio soldier.Hp
                  CarryingBergen = soldier.CarryingBergen
                  Food = soldier.Readiness.Food
                  Hydration = soldier.Readiness.Hydration
                  Warmth = soldier.Readiness.Warmth
                  Dryness = soldier.Readiness.Dryness
                  Stamina = soldier.Stamina
                  MaxStamina = Readiness.maxStamina soldier.Readiness
                  IsSprinting = soldier.IsSprinting
                  Stance = soldier.Stance
                  AccuracyMultiplier = Readiness.accuracyMultiplier soldier.Readiness * Suppression.accuracyMultiplier soldier.Suppression
                  OrderKind = orderKind
                  MoveTarget = moveTarget
                  AttackTargetId = attackTargetId
                  ReviveTargetId = reviveTargetId
                  InteractTargetId = interactTargetId
                  IsSearching = isSearching
                  IsRigging = isRigging
                  IsBreaching = isBreaching
                  ActiveInteractionNodeId = activeNodeId
                  InteractionRemainingSeconds = remainingSec
                  InteractionDurationSeconds = durationSec
                  HasPocketItem = hasPocketItem
                  PocketItem = pocketItemDto
                  CarriedBergenLoot = carriedLootDtos
                  InCover = coverGrade <> CoverGrade.None
                  CoverGrade = coverGrade
                  CoverNormal = coverNormal
                  WeaponCooldown = soldier.WeaponCooldown
                  EquippedCalibre = soldier.EquippedCalibre
                  AmmoRounds = soldier.AmmoRounds
                  Suppression = soldier.Suppression
                  IsPinned = Suppression.isPinned soldier.Suppression
                  Grenades = soldier.Grenades
                  PrimaryWeapon = soldier.Loadout.PrimaryWeapon
                  ActiveWeaponSlot = soldier.ActiveWeaponSlot
                  HasSuppressed9mm = soldier.Loadout.HasSuppressed9mm
                  HasFsDagger = soldier.Loadout.HasFsDagger
                  EntryTool = soldier.Loadout.EntryTool
                  Ammo22LrRounds = soldier.Ammo22LrRounds
                  Ammo9mmRounds = soldier.Ammo9mmRounds
                  SmokeGrenades = soldier.Loadout.SmokeGrenades
                  DelayPe8Charges = soldier.Loadout.DelayPe8Charges
                  ThermiteCharges = soldier.Loadout.ThermiteCharges
                  ClaymoreMines = soldier.Loadout.ClaymoreMines })
            |> Seq.toArray

        let patrol =
            state.Patrol
            |> Map.toSeq
            |> Seq.map (fun (_, memberState) ->
                let coverGrade, coverNormal =
                    match memberState.Cover with
                    | Some slot when slot.Grade <> CoverGrade.None -> slot.Grade, slot.Normal
                    | _ -> CoverGrade.None, Vec3.zero

                let posture =
                    match memberState.Posture with
                    | Patrolling -> PatrolPostureKind.Patrolling
                    | Investigating -> PatrolPostureKind.Investigating
                    | Engaging -> PatrolPostureKind.Engaging
                    | Routing -> PatrolPostureKind.Routing
                    | FallingBack -> PatrolPostureKind.FallingBack
                    | RunningOffMap -> PatrolPostureKind.RunningOffMap
                    | EscapedOffMap -> PatrolPostureKind.EscapedOffMap

                let hasWaypoint, currentWaypoint =
                    match memberState.Waypoints with
                    | [] -> false, Vec3.zero
                    | waypoints ->
                        let idx =
                            if memberState.CurrentWaypointIndex >= 0 then
                                memberState.CurrentWaypointIndex % waypoints.Length
                            else
                                0
                        true, waypoints.[idx]

                let hasMoveTarget, moveTarget =
                    match memberState.MoveTarget with
                    | Some target -> true, target
                    | None -> false, Vec3.zero

                let hasKnownThreat, knownThreatPos =
                    match memberState.KnownThreatPosition with
                    | Some pos -> true, pos
                    | None -> false, Vec3.zero

                { Id = ActorId.value memberState.Id
                  Position = memberState.Position
                  Hp = memberState.Hp
                  IsSpotted = memberState.IsSpotted
                  CoverGrade = coverGrade
                  CoverNormal = coverNormal
                  Posture = posture
                  CurrentWaypoint = currentWaypoint
                  HasWaypoint = hasWaypoint
                  WeaponCooldown = memberState.WeaponCooldown
                  Facing = memberState.Facing
                  Stance = memberState.Stance
                  HasMoveTarget = hasMoveTarget
                  MoveTarget = moveTarget
                  Awareness = memberState.Awareness
                  ShockRemainingSeconds = memberState.ShockRemainingSeconds
                  HasKnownThreat = hasKnownThreat
                  KnownThreatPosition = knownThreatPos
                  IsQrfMember = memberState.IsQrfMember
                  Suppression = memberState.Suppression
                  IsPinned = Suppression.isPinned memberState.Suppression
                  IsArmoured = memberState.IsArmoured })
            |> Seq.toArray

        let outcomeKind, extractedIds, lostIds =
            match state.Outcome with
            | InProgress -> MissionOutcomeKind.InProgress, Array.empty, Array.empty
            | Victory(extracted, lost) ->
                MissionOutcomeKind.Victory,
                extracted |> List.map ActorId.value |> List.toArray,
                lost |> List.map ActorId.value |> List.toArray
            | Defeat -> MissionOutcomeKind.Defeat, Array.empty, Array.empty
            | RetreatedMapEdge(retreated, lost) ->
                MissionOutcomeKind.Retreated,
                retreated |> List.map ActorId.value |> List.toArray,
                lost |> List.map ActorId.value |> List.toArray
            | ScatteredByQrf(scattered, lost) ->
                MissionOutcomeKind.Scattered,
                scattered |> List.map ActorId.value |> List.toArray,
                lost |> List.map ActorId.value |> List.toArray

        let hasBergenCache, bergenCachePosition =
            match state.BergenCache with
            | Uncached -> false, Vec3.zero
            | CachedAt pos -> true, pos

        let effectiveSightRange = Weather.effectiveSightRange state.Weather state.MaxSightRange

        let droneSnapshot =
            match state.Drone with
            | None -> DroneSnapshotDto.Empty
            | Some drone ->
                let opPos =
                    state.Soldiers
                    |> Map.tryFind drone.OperatorId
                    |> Option.map (fun s -> s.Position)
                    |> Option.defaultValue drone.Position
                let maxRange = Weather.droneMaxRange state.Weather Simulation.DefaultDroneMaxRange
                let reconRadius = Weather.droneReconRadius state.Weather Simulation.DefaultDroneReconRadius
                let signalQuality =
                    if drone.FlightMode = DroneFlightMode.Grounded || drone.Battery <= 0.0f || maxRange <= 0.0f then
                        0.0f
                    else
                        let dist = Vec3.distance (Vec3.flattenXZ drone.Position) (Vec3.flattenXZ opPos)
                        let rangeFactor = 1.0f - 0.5f * Math.Clamp(dist / max 1e-4f maxRange, 0.0f, 1.0f)
                        Math.Clamp(rangeFactor * Math.Clamp(drone.Battery, 0.0f, 1.0f), 0.0f, 1.0f)
                { HasDrone = true
                  OperatorId = ActorId.value drone.OperatorId
                  OperatorPosition = opPos
                  Position = drone.Position
                  TargetPosition = drone.TargetPosition
                  Battery = drone.Battery
                  FlightMode = drone.FlightMode
                  MaxRange = maxRange
                  ReconRadius = reconRadius
                  SignalQuality = signalQuality }

        let hasCampfire = state.CampfirePosition.IsSome
        let campfirePos = state.CampfirePosition |> Option.defaultValue Vec3.zero
        let hasBaseEntrance = Simulation.hasWoodlandBaseEntrance state.BaseEntrance
        let baseEntranceZone =
            state.BaseEntrance
            |> Option.defaultValue { Center = Vec3.zero; Radius = 3.0f; IsWoodland = false }
        let canExtract =
            outcomeKind = MissionOutcomeKind.InProgress
            && (state.AllowOpenExtraction || state.IsPatrolRouted)
            && (hasBaseEntrance || hasBergenCache)
        let canRetreatMapEdge =
            outcomeKind = MissionOutcomeKind.InProgress
            && state.AllowOpenExtraction
            && not hasBaseEntrance
        let hasBaseExposure = state.BaseExposure.IsSome
        let baseExposure = state.BaseExposure |> Option.defaultValue BaseExposureSummary.Empty

        let lootNodeDtos =
            state.LootNodes
            |> Map.toSeq
            |> Seq.map (snd >> toLootNodeSnapshotDto)
            |> Seq.toArray

        let cachedLootDtos =
            state.CachedBergenLoot
            |> List.map toSupplyBundleDto
            |> List.toArray

        let effectiveQrfWaveState = QrfWave.effectiveState state
        let hasQrfTimer, qrfRemainingSeconds, qrfPhase, isQrfWaveActive =
            match effectiveQrfWaveState with
            | Dormant -> false, 0.0f, QrfPhaseKind.Dormant, false
            | Countdown remaining -> true, max 0.0f remaining, QrfPhaseKind.Countdown, false
            | WaveActive(_, nextWaveSeconds) -> true, max 0.0f nextWaveSeconds, QrfPhaseKind.WaveActive, true

        let hasCommsRelay =
            state.LootNodes |> Map.exists (fun _ node -> node.Kind = LootNodeKind.CommsRelay)

        let canRigRelay = Simulation.canRigRelay state

        let activeGrenadeDtos =
            state.ActiveGrenades
            |> List.map (fun g ->
                { Id = g.Id
                  ThrowerId = ActorId.value g.ThrowerId
                  Origin = g.Origin
                  Target = g.Target
                  RemainingSeconds = g.RemainingSeconds
                  TotalSeconds = g.TotalSeconds })
            |> List.toArray

        let claymoreDtos : EmplacedClaymoreDto[] =
            state.EmplacedClaymores
            |> List.map (fun m ->
                { Id = m.Id
                  OwnerId = ActorId.value m.OwnerId
                  Position = m.Position
                  Facing = m.Facing
                  Mode = m.Mode
                  IsArmed = m.ArmingRemainingSeconds <= 0.0f
                  ArmingRemainingSeconds = m.ArmingRemainingSeconds })
            |> List.toArray

        let smokeCloudDtos : ActiveSmokeCloudDto[] =
            state.ActiveSmokeClouds
            |> List.filter (fun c -> c.FuseRemainingSeconds <= 0.0f)
            |> List.map (fun c ->
                { Id = c.Id
                  ThrowerId = ActorId.value c.ThrowerId
                  Center = c.Center
                  Radius = c.Radius
                  RemainingSeconds = c.RemainingSeconds
                  TotalSeconds = c.TotalSeconds })
            |> List.toArray

        let hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds =
            match state.SiteRadioConfirmRemainingSeconds with
            | Some rem -> true, max 0.0f rem
            | None -> false, 0.0f

        let tacticalFixtureDtos =
            state.TacticalFixtures
            |> Map.toSeq
            |> Seq.map (snd >> toTacticalFixtureSnapshotDto)
            |> Seq.toArray

        SimulationSnapshotDto(
            state.ElapsedSeconds,
            soldiers,
            patrol,
            state.IsPatrolRouted,
            outcomeKind,
            state.PatrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            state.FirstAidKits,
            extractedIds,
            lostIds,
            droneSnapshot,
            state.Weather,
            effectiveSightRange,
            state.Roe,
            state.PatrolGoal,
            hasCampfire,
            campfirePos,
            state.PatrolFallbackState,
            canExtract,
            lootNodeDtos,
            cachedLootDtos,
            state.TrackAmmo,
            state.EnablePatrolRunners,
            state.EscapedRunnerIds |> List.map ActorId.value |> List.toArray,
            state.EnableQrfTimer,
            hasQrfTimer,
            qrfRemainingSeconds,
            hasCommsRelay,
            state.IsRelayRigged,
            canRigRelay,
            state.MapBounds,
            hasBaseEntrance,
            baseEntranceZone,
            canRetreatMapEdge,
            hasBaseExposure,
            baseExposure,
            qrfPhase,
            state.QrfWaveCount,
            isQrfWaveActive,
            activeGrenadeDtos,
            hasSiteRadioConfirmTimer,
            siteRadioConfirmRemainingSeconds,
            tacticalFixtureDtos,
            smokeCloudDtos,
            claymoreDtos)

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
                      if Loadout.isPositionedKitKey c.TargetId then
                          yield UseKitItemAt(ActorId c.ActorId, c.TargetId, c.Destination)
                      else
                          yield UseKitItem(ActorId c.ActorId, c.TargetId)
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

        ToSnapshot nextState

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

        let tierForActor (actorId: ActorId) : AcousticTier =
            match Map.tryFind actorId nextState.Soldiers with
            | Some soldier -> Acoustics.tierForSoldier soldier
            | None -> AcousticTier.LoudUnsuppressed

        let makeEventDto kind actorId targetId pos targetPos hit dmg remHp tier : SimEventDto =
            { Kind = kind
              ActorId = actorId
              TargetId = targetId
              Position = pos
              TargetPosition = targetPos
              Hit = hit
              Damage = dmg
              RemainingHp = remHp
              AcousticTier = tier }

        let eventDtos =
            events
            |> List.map (fun ev ->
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
                    makeEventDto SimEventKind.SquadExtracted (String.Join(",", extracted |> List.map ActorId.value)) (String.Join(",", lost |> List.map ActorId.value)) Vec3.zero Vec3.zero true extracted.Length lost.Length AcousticTier.LoudUnsuppressed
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
                    makeEventDto SimEventKind.ClaymoreDetonated (ActorId.value ownerId) (mineId.ToString()) pos pos true mineId 0 AcousticTier.LoudUnsuppressed)
            |> List.toArray

        StepResultDto(nextState, ToSnapshot nextState, eventDtos)
