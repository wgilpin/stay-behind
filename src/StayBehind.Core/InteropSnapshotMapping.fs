namespace StayBehind.Core

open System

module internal InteropSnapshotMapping =
    let toSupplyBundleDto = InteropActorSnapshotMapping.toSupplyBundleDto
    let toLootNodeSnapshotDto = InteropActorSnapshotMapping.toLootNodeSnapshotDto

    let ToSnapshot (state: SimulationState) : SimulationSnapshotDto =
        let soldiers =
            state.Soldiers
            |> Map.toSeq
            |> Seq.map (snd >> InteropActorSnapshotMapping.toSoldierSnapshotDto)
            |> Seq.toArray

        let patrol =
            state.Patrol
            |> Map.toSeq
            |> Seq.map (snd >> InteropActorSnapshotMapping.toPatrolMemberSnapshotDto)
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

        let dawnLightLevel = NightClock.dawnLightLevel state.NightMinutes
        let effectiveSightRange = Weather.effectiveSightRangeWithLight state.Weather dawnLightLevel state.MaxSightRange
        let clockText = NightClock.formatClock24h state.NightMinutes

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
            |> Seq.map (snd >> InteropFixtureMapping.toTacticalFixtureSnapshotDto)
            |> Seq.toArray

        let hasActiveFloodlights = not (List.isEmpty state.ParishModifiers.ActiveFloodlightZones)
        let maxFloodlightSightMultiplier =
            if hasActiveFloodlights then AiVision.FloodlightDetectionRangeMultiplier else 1.0f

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
            claymoreDtos,
            SortieResolution.isUntouchedSortie state,
            SortieResolution.canScrubSortie state,
            state.IsSortieScrubbed,
            SortieResolution.classifyExtractionTier state,
            state.DiscoveredOccupationIds |> Set.toArray,
            state.RemainingGarrisonReserve,
            state.SiteId,
            state.NightMinutes,
            dawnLightLevel,
            clockText,
            state.ParishModifiers.IsHeadworksVulnerable,
            hasActiveFloodlights,
            maxFloodlightSightMultiplier)
