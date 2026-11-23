namespace StayBehind.Core

type SimulationSnapshotDto
    (
        elapsedSeconds: float32,
        soldiers: SoldierSnapshotDto[],
        patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool,
        outcome: MissionOutcomeKind,
        patrolRetreatExit: Vec3,
        hasBergenCache: bool,
        bergenCachePosition: Vec3,
        firstAidKits: int,
        extractedSoldierIds: string[],
        lostSoldierIds: string[],
        drone: DroneSnapshotDto,
        weather: WeatherCondition,
        effectiveSightRange: float32,
        roe: SquadRoe,
        patrolGoal: PatrolGoalKind,
        hasCampfire: bool,
        campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState,
        canExtract: bool,
        lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[],
        trackAmmo: bool,
        enablePatrolRunners: bool,
        escapedRunnerIds: string[],
        isQrfEnabled: bool,
        hasQrfTimer: bool,
        qrfRemainingSeconds: float32,
        hasCommsRelay: bool,
        isRelayRigged: bool,
        canRigRelay: bool,
        mapBounds: MapBounds,
        hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone,
        canRetreatMapEdge: bool,
        hasBaseExposure: bool,
        baseExposure: BaseExposureSummary,
        qrfPhase: QrfPhaseKind,
        qrfWaveCount: int,
        isQrfWaveActive: bool,
        activeGrenades: ActiveGrenadeDto[],
        hasSiteRadioConfirmTimer: bool,
        siteRadioConfirmRemainingSeconds: float32,
        tacticalFixtures: TacticalFixtureSnapshotDto[],
        smokeClouds: ActiveSmokeCloudDto[],
        emplacedClaymores: EmplacedClaymoreDto[],
        isUntouchedSortie: bool,
        canScrubSortie: bool,
        isSortieScrubbed: bool,
        extractionTier: SortieExtractionTier,
        discoveredOccupationIds: string[],
        remainingGarrisonReserve: int,
        siteId: string,
        nightMinutes: float32,
        dawnLightLevel: float32,
        clockText: string,
        isHeadworksVulnerable: bool,
        hasActiveFloodlights: bool,
        maxFloodlightSightMultiplier: float32
    ) =
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier, discoveredOccupationIds: string[], remainingGarrisonReserve: int, siteId: string, nightMinutes: float32, dawnLightLevel: float32, clockText: string, isHeadworksVulnerable: bool) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, discoveredOccupationIds, remainingGarrisonReserve, siteId, nightMinutes, dawnLightLevel, clockText, isHeadworksVulnerable, false, 1.0f)
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier, discoveredOccupationIds: string[], remainingGarrisonReserve: int, siteId: string, nightMinutes: float32, dawnLightLevel: float32, clockText: string) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, discoveredOccupationIds, remainingGarrisonReserve, siteId, nightMinutes, dawnLightLevel, clockText, false)
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier, discoveredOccupationIds: string[], remainingGarrisonReserve: int, siteId: string) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, discoveredOccupationIds, remainingGarrisonReserve, siteId, 0.0f, 0.0f, "22:00")
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier, discoveredOccupationIds: string[], remainingGarrisonReserve: int) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, discoveredOccupationIds, remainingGarrisonReserve, "")
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier, discoveredOccupationIds: string[]) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, discoveredOccupationIds, System.Int32.MaxValue, "")
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[], isUntouchedSortie: bool, canScrubSortie: bool, isSortieScrubbed: bool, extractionTier: SortieExtractionTier) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, isUntouchedSortie, canScrubSortie, isSortieScrubbed, extractionTier, Array.empty)
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[], emplacedClaymores: EmplacedClaymoreDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, emplacedClaymores, false, false, false, SortieExtractionTier.MissionComplete)
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[], isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3, hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int, extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto, weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe, patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3, patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[], cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool, escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool, qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool, canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool, baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool, baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int, isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[], hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32, tacticalFixtures: TacticalFixtureSnapshotDto[], smokeClouds: ActiveSmokeCloudDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, smokeClouds, Array.empty)
    new(
        elapsedSeconds: float32,
        soldiers: SoldierSnapshotDto[],
        patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool,
        outcome: MissionOutcomeKind,
        patrolRetreatExit: Vec3,
        hasBergenCache: bool,
        bergenCachePosition: Vec3,
        firstAidKits: int,
        extractedSoldierIds: string[],
        lostSoldierIds: string[],
        drone: DroneSnapshotDto,
        weather: WeatherCondition,
        effectiveSightRange: float32,
        roe: SquadRoe,
        patrolGoal: PatrolGoalKind,
        hasCampfire: bool,
        campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState,
        canExtract: bool,
        lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[],
        trackAmmo: bool,
        enablePatrolRunners: bool,
        escapedRunnerIds: string[],
        isQrfEnabled: bool,
        hasQrfTimer: bool,
        qrfRemainingSeconds: float32,
        hasCommsRelay: bool,
        isRelayRigged: bool,
        canRigRelay: bool,
        mapBounds: MapBounds,
        hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone,
        canRetreatMapEdge: bool,
        hasBaseExposure: bool,
        baseExposure: BaseExposureSummary,
        qrfPhase: QrfPhaseKind,
        qrfWaveCount: int,
        isQrfWaveActive: bool,
        activeGrenades: ActiveGrenadeDto[],
        hasSiteRadioConfirmTimer: bool,
        siteRadioConfirmRemainingSeconds: float32,
        tacticalFixtures: TacticalFixtureSnapshotDto[]
    ) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit, hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone, weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition, patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners, escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged, canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge, hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades, hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, tacticalFixtures, Array.empty, Array.empty)
    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool,
        baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int,
        isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[],
        hasSiteRadioConfirmTimer: bool, siteRadioConfirmRemainingSeconds: float32) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge,
            hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades,
            hasSiteRadioConfirmTimer, siteRadioConfirmRemainingSeconds, Array.empty)
    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool,
        baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int,
        isQrfWaveActive: bool, activeGrenades: ActiveGrenadeDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge,
            hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, activeGrenades,
            false, 0.0f)
    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool,
        baseExposure: BaseExposureSummary, qrfPhase: QrfPhaseKind, qrfWaveCount: int,
        isQrfWaveActive: bool) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge,
            hasBaseExposure, baseExposure, qrfPhase, qrfWaveCount, isQrfWaveActive, Array.empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool, mapBounds: MapBounds, hasBaseEntrance: bool,
        baseEntranceZone: BaseEntranceZone, canRetreatMapEdge: bool, hasBaseExposure: bool,
        baseExposure: BaseExposureSummary) =
        let inferredPhase =
            if hasQrfTimer then QrfPhaseKind.Countdown else QrfPhaseKind.Dormant
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, mapBounds, hasBaseEntrance, baseEntranceZone, canRetreatMapEdge,
            hasBaseExposure, baseExposure, inferredPhase, 0, false)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool, mapBounds: MapBounds) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, mapBounds, false, { Center = Vec3.zero; Radius = 3.0f; IsWoodland = false },
            false, false, BaseExposureSummary.Empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32, hasCommsRelay: bool, isRelayRigged: bool,
        canRigRelay: bool) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, hasCommsRelay, isRelayRigged,
            canRigRelay, MapBounds.create -30.0f 30.0f -30.0f 30.0f)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[], isQrfEnabled: bool, hasQrfTimer: bool,
        qrfRemainingSeconds: float32) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, isQrfEnabled, hasQrfTimer, qrfRemainingSeconds, false, false, false)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool, enablePatrolRunners: bool,
        escapedRunnerIds: string[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, enablePatrolRunners,
            escapedRunnerIds, false, false, 0.0f)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[], trackAmmo: bool) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, trackAmmo, false, Array.empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool, lootNodes: LootNodeSnapshotDto[],
        cachedBergenLoot: SupplyBundleDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, lootNodes, cachedBergenLoot, false)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState, canExtract: bool) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, canExtract, Array.empty, Array.empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3,
        patrolFallbackState: PatrolFallbackState) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            patrolFallbackState, hasBergenCache && isPatrolRouted && outcome = MissionOutcomeKind.InProgress)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe,
        patrolGoal: PatrolGoalKind, hasCampfire: bool, campfirePosition: Vec3) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, patrolGoal, hasCampfire, campfirePosition,
            PatrolFallbackState.NotTriggered)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32, roe: SquadRoe) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, roe, PatrolGoalKind.WaypointPatrol, false, Vec3.zero)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto,
        weather: WeatherCondition, effectiveSightRange: float32) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            weather, effectiveSightRange, SquadRoe.WeaponsFree)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[], drone: DroneSnapshotDto) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds, drone,
            WeatherCondition.Clear, Simulation.DefaultMaxSightRange)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int,
        extractedSoldierIds: string[], lostSoldierIds: string[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, extractedSoldierIds, lostSoldierIds,
            DroneSnapshotDto.Empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3, firstAidKits: int) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, firstAidKits, Array.empty, Array.empty,
            DroneSnapshotDto.Empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3,
        hasBergenCache: bool, bergenCachePosition: Vec3) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            hasBergenCache, bergenCachePosition, Combat.DefaultFirstAidKits, Array.empty, Array.empty)

    new(
        elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[],
        isPatrolRouted: bool, outcome: MissionOutcomeKind, patrolRetreatExit: Vec3) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, isPatrolRouted, outcome, patrolRetreatExit,
            false, Vec3.zero, Combat.DefaultFirstAidKits)

    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, patrol, false, MissionOutcomeKind.InProgress, Vec3.zero,
            false, Vec3.zero, Combat.DefaultFirstAidKits)

    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds, soldiers, Array.empty, false, MissionOutcomeKind.InProgress, Vec3.zero,
            false, Vec3.zero, Combat.DefaultFirstAidKits)

    member _.ElapsedSeconds = elapsedSeconds
    member _.Soldiers = soldiers
    member _.Patrol = if isNull (box patrol) then Array.empty else patrol
    member _.IsPatrolRouted = isPatrolRouted
    member _.Outcome = outcome
    member _.PatrolRetreatExit = patrolRetreatExit
    member _.HasBergenCache = hasBergenCache
    member _.BergenCachePosition = bergenCachePosition
    member _.FirstAidKits = firstAidKits
    member _.ExtractedSoldierIds = if isNull (box extractedSoldierIds) then Array.empty else extractedSoldierIds
    member _.LostSoldierIds = if isNull (box lostSoldierIds) then Array.empty else lostSoldierIds
    member _.Drone = drone
    member _.HasDrone = drone.HasDrone
    member _.Weather = weather
    member _.EffectiveSightRange = effectiveSightRange
    member _.Roe = roe
    member _.PatrolGoal = patrolGoal
    member _.HasCampfire = hasCampfire
    member _.CampfirePosition = campfirePosition
    member _.PatrolFallbackState = patrolFallbackState
    member _.CanExtract = canExtract
    member _.LootNodes = if isNull (box lootNodes) then Array.empty else lootNodes
    member _.CachedBergenLoot = if isNull (box cachedBergenLoot) then Array.empty else cachedBergenLoot
    member _.TrackAmmo = trackAmmo
    member _.EnablePatrolRunners = enablePatrolRunners
    member _.EscapedRunnerIds = if isNull (box escapedRunnerIds) then Array.empty else escapedRunnerIds
    member _.IsQrfEnabled = isQrfEnabled
    member _.HasQrfTimer = hasQrfTimer
    member _.QrfRemainingSeconds = qrfRemainingSeconds
    member _.HasCommsRelay = hasCommsRelay
    member _.IsRelayRigged = isRelayRigged
    member _.CanRigRelay = canRigRelay
    member _.MapBounds = mapBounds
    member _.HasBaseEntrance = hasBaseEntrance
    member _.BaseEntranceZone = baseEntranceZone
    member _.CanRetreatMapEdge = canRetreatMapEdge
    member _.HasBaseExposure = hasBaseExposure
    member _.BaseExposure = baseExposure
    member _.QrfPhase = qrfPhase
    member _.QrfWaveCount = qrfWaveCount
    member _.IsQrfWaveActive = isQrfWaveActive
    member _.ActiveGrenades = if isNull (box activeGrenades) then Array.empty else activeGrenades
    member _.HasSiteRadioConfirmTimer = hasSiteRadioConfirmTimer
    member _.SiteRadioConfirmRemainingSeconds = siteRadioConfirmRemainingSeconds
    member _.EmplacedClaymores = if isNull (box emplacedClaymores) then Array.empty else emplacedClaymores
    member _.SmokeClouds = if isNull (box smokeClouds) then Array.empty else smokeClouds
    member _.TacticalFixtures = if isNull (box tacticalFixtures) then Array.empty else tacticalFixtures
    member _.IsUntouchedSortie = isUntouchedSortie
    member _.CanScrubSortie = canScrubSortie
    member _.IsSortieScrubbed = isSortieScrubbed
    member _.ExtractionTier = extractionTier
    member _.DiscoveredOccupationIds = if isNull (box discoveredOccupationIds) then Array.empty else discoveredOccupationIds
    member _.RemainingGarrisonReserve = remainingGarrisonReserve
    member _.SiteId = if isNull siteId then "" else siteId
    member _.NightMinutes = nightMinutes
    member _.DawnLightLevel = System.Math.Clamp(dawnLightLevel, 0.0f, 1.0f)
    member _.ClockText = if System.String.IsNullOrWhiteSpace clockText then NightClock.formatClock24h nightMinutes else clockText
    member _.IsHeadworksVulnerable = isHeadworksVulnerable
    member _.HasActiveFloodlights = hasActiveFloodlights
    member _.MaxFloodlightSightMultiplier = if hasActiveFloodlights then max 1.0f maxFloodlightSightMultiplier else 1.0f
    member _.OpenBreachIds =
        if isNull (box tacticalFixtures) then Array.empty
        else tacticalFixtures |> Array.choose (fun f -> if f.IsOpen then Some f.Id else None)
    member _.DestroyedFixtureIds =
        if isNull (box tacticalFixtures) then Array.empty
        else tacticalFixtures |> Array.choose (fun f -> if f.IsDestroyed then Some f.Id else None)
    member _.TotalSquadGrenades =
        if isNull (box soldiers) then
            0
        else
            soldiers |> Array.sumBy (fun s -> if s.Hp > 0 then max 0 s.Grenades else 0)

type StepResultDto(state: SimulationState, snapshot: SimulationSnapshotDto, events: SimEventDto[]) =
    member _.State = state
    member _.Snapshot = snapshot
    member _.Events = events
