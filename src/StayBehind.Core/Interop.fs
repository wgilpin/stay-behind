namespace StayBehind.Core

open System
open System.Collections.Generic

[<Struct>]
type SoldierSpawnDto =
    { Id: string
      Position: Vec3 }

[<Struct>]
type PatrolSpawnDto =
    { Id: string
      Position: Vec3 }

[<Struct>]
type PatrolAiSpawnDto =
    { Id: string
      Position: Vec3
      Waypoints: Vec3[] }

[<Struct>]
type ScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      Spawns: SoldierSpawnDto[] }

[<Struct>]
type PatrolScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      Soldiers: SoldierSpawnDto[]
      Patrol: PatrolSpawnDto[] }

[<Struct>]
type CombatScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      WeaponDamage: int
      Seed: uint32
      Soldiers: SoldierSpawnDto[]
      Patrol: PatrolSpawnDto[] }

[<Struct>]
type PatrolAiScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      WeaponDamage: int
      Seed: uint32
      PatrolRetreatExit: Vec3
      Soldiers: SoldierSpawnDto[]
      Patrol: PatrolAiSpawnDto[] }

[<Struct>]
type SurvivalScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      WeaponDamage: int
      Seed: uint32
      PatrolRetreatExit: Vec3
      StartCarryingBergens: bool
      FirstAidKits: int
      Soldiers: SoldierSpawnDto[]
      Patrol: PatrolAiSpawnDto[] }

[<Struct>]
type Slice1ScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      SoldierWeaponCooldownSeconds: float32
      WeaponDamage: int
      PatrolWeaponDamage: int
      PatrolHp: int
      Seed: uint32
      PatrolRetreatExit: Vec3
      StartCarryingBergens: bool
      FirstAidKits: int
      DroneOperatorId: string
      InitialWeather: WeatherCondition
      InitialRoe: SquadRoe
      PatrolGoal: PatrolGoalKind
      HasCampfire: bool
      CampfirePosition: Vec3
      WaypointDwellSeconds: float32
      AllowOpenExtraction: bool
      EnablePatrolRunners: bool
      EnableQrfTimer: bool
      QrfTriggerDurationSeconds: float32
      TrackAmmo: bool
      Soldiers: SoldierSpawnDto[]
      Patrol: PatrolAiSpawnDto[] }

type PatrolPostureKind =
    | Patrolling = 0
    | Engaging = 1
    | Routing = 2
    | FallingBack = 3
    | RunningOffMap = 4
    | EscapedOffMap = 5

type MissionOutcomeKind =
    | InProgress = 0
    | Victory = 1
    | Defeat = 2
    | Retreated = 3
    | Scattered = 4

type OrderKind =
    | Hold = 0
    | MoveTo = 1
    | AttackTarget = 2
    | ReviveAlly = 3
    | CacheBergens = 4
    | PilotDrone = 5
    | Extract = 6
    | Interact = 7
    | RetreatMapEdge = 8

[<Struct>]
type SupplyBundleDto =
    { Kind: SupplyKind
      WeightClass: SupplyWeightClass
      Quantity: int }
    static member Empty : SupplyBundleDto =
        { Kind = SupplyKind.Meds
          WeightClass = SupplyWeightClass.Light
          Quantity = 0 }

[<Struct>]
type LootNodeSnapshotDto =
    { Id: string
      Kind: LootNodeKind
      Position: Vec3
      Label: string
      Contents: SupplyBundleDto[]
      SearchDurationSeconds: float32 }

[<Struct>]
type SoldierSnapshotDto =
    { Id: string
      Position: Vec3
      Hp: int
      RevivedCap: int
      HpRatio: float32
      CarryingBergen: bool
      Food: float32
      Hydration: float32
      Warmth: float32
      Dryness: float32
      Stamina: float32
      MaxStamina: float32
      IsSprinting: bool
      Stance: SoldierStance
      AccuracyMultiplier: float32
      OrderKind: OrderKind
      MoveTarget: Vec3
      AttackTargetId: string
      ReviveTargetId: string
      InteractTargetId: string
      IsSearching: bool
      IsRigging: bool
      ActiveInteractionNodeId: string
      InteractionRemainingSeconds: float32
      InteractionDurationSeconds: float32
      HasPocketItem: bool
      PocketItem: SupplyBundleDto
      CarriedBergenLoot: SupplyBundleDto[]
      InCover: bool
      CoverGrade: CoverGrade
      CoverNormal: Vec3
      WeaponCooldown: float32
      EquippedCalibre: RifleCalibre
      AmmoRounds: int }

[<Struct>]
type DroneSnapshotDto =
    { HasDrone: bool
      OperatorId: string
      OperatorPosition: Vec3
      Position: Vec3
      TargetPosition: Vec3
      Battery: float32
      FlightMode: DroneFlightMode
      MaxRange: float32
      ReconRadius: float32
      SignalQuality: float32 }
    static member Empty : DroneSnapshotDto =
        { HasDrone = false
          OperatorId = ""
          OperatorPosition = Vec3.zero
          Position = Vec3.zero
          TargetPosition = Vec3.zero
          Battery = 0.0f
          FlightMode = DroneFlightMode.Grounded
          MaxRange = 0.0f
          ReconRadius = 0.0f
          SignalQuality = 0.0f }

[<Struct>]
type PatrolMemberSnapshotDto =
    { Id: string
      Position: Vec3
      Hp: int
      IsSpotted: bool
      CoverGrade: CoverGrade
      CoverNormal: Vec3
      Posture: PatrolPostureKind
      CurrentWaypoint: Vec3
      HasWaypoint: bool
      WeaponCooldown: float32
      Facing: Vec3
      Stance: SoldierStance
      HasMoveTarget: bool
      MoveTarget: Vec3
      Awareness: float32
      ShockRemainingSeconds: float32
      HasKnownThreat: bool
      KnownThreatPosition: Vec3 }

[<Struct>]
type NavSteerEntryDto =
    { ActorId: string
      Steer: Vec3 }

[<Struct>]
type SightlineEntryDto =
    { ObserverId: string
      TargetId: string
      HasLineOfSight: bool
      TargetCover: CoverGrade
      Distance: float32 }

[<Struct>]
type AdjacentCoverEntryDto =
    { ActorId: string
      Grade: CoverGrade
      Normal: Vec3 }

[<Struct>]
type NearbyCoverEntryDto =
    { ActorId: string
      Position: Vec3
      Grade: CoverGrade
      Normal: Vec3 }

type SensorSnapshotDto
    (
        navSteers: NavSteerEntryDto[],
        sightlines: SightlineEntryDto[],
        adjacentCover: AdjacentCoverEntryDto[],
        nearbyCover: NearbyCoverEntryDto[]
    ) =
    new(navSteers: NavSteerEntryDto[], sightlines: SightlineEntryDto[], adjacentCover: AdjacentCoverEntryDto[]) =
        SensorSnapshotDto(navSteers, sightlines, adjacentCover, Array.empty)

    new(navSteers: NavSteerEntryDto[], sightlines: SightlineEntryDto[]) =
        SensorSnapshotDto(navSteers, sightlines, Array.empty, Array.empty)

    new(navSteers: NavSteerEntryDto[]) =
        SensorSnapshotDto(navSteers, Array.empty, Array.empty, Array.empty)

    member _.NavSteers =
        if isNull (box navSteers) then Array.empty else navSteers

    member _.Sightlines =
        if isNull (box sightlines) then Array.empty else sightlines

    member _.AdjacentCover =
        if isNull (box adjacentCover) then Array.empty else adjacentCover

    member _.NearbyCover =
        if isNull (box nearbyCover) then Array.empty else nearbyCover

type PlayerCommandKind =
    | MoveSoldier = 0
    | AttackTarget = 1
    | CacheBergens = 2
    | Revive = 3
    | SetSprint = 4
    | Extract = 5
    | PilotDrone = 6
    | GroundDrone = 7
    | SetWeather = 8
    | SetStance = 9
    | SetSquadRoe = 10
    | Interact = 11
    | RetrieveBergens = 12
    | RetreatMapEdge = 13

[<Struct>]
type PlayerCommandDto =
    { Kind: PlayerCommandKind
      ActorId: string
      Destination: Vec3
      TargetId: string }
    static member Move(actorId: string, destination: Vec3) : PlayerCommandDto =
        { Kind = PlayerCommandKind.MoveSoldier
          ActorId = actorId
          Destination = destination
          TargetId = "" }

    static member Attack(actorId: string, targetId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.AttackTarget
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = targetId }

    static member CacheBergens(actorId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.CacheBergens
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = "" }

    static member RetrieveBergens(actorId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.RetrieveBergens
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = "" }

    static member Interact(actorId: string, lootNodeId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.Interact
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = lootNodeId }

    static member Revive(actorId: string, allyId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.Revive
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = allyId }

    static member SetSprint(actorId: string, isSprinting: bool) : PlayerCommandDto =
        { Kind = PlayerCommandKind.SetSprint
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = if isSprinting then "true" else "false" }

    static member Extract(actorId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.Extract
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = "" }

    static member ExtractSquad() : PlayerCommandDto =
        { Kind = PlayerCommandKind.Extract
          ActorId = ""
          Destination = Vec3.zero
          TargetId = "" }

    static member RetreatMapEdge(actorId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.RetreatMapEdge
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = "" }

    static member RetreatSquad() : PlayerCommandDto =
        { Kind = PlayerCommandKind.RetreatMapEdge
          ActorId = ""
          Destination = Vec3.zero
          TargetId = "" }

    static member PilotDrone(actorId: string, destination: Vec3) : PlayerCommandDto =
        { Kind = PlayerCommandKind.PilotDrone
          ActorId = actorId
          Destination = destination
          TargetId = "" }

    static member GroundDrone(actorId: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.GroundDrone
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = "" }

    static member GroundDrone() : PlayerCommandDto =
        { Kind = PlayerCommandKind.GroundDrone
          ActorId = ""
          Destination = Vec3.zero
          TargetId = "" }

    static member SetWeather(weather: WeatherCondition) : PlayerCommandDto =
        { Kind = PlayerCommandKind.SetWeather
          ActorId = ""
          Destination = Vec3.zero
          TargetId = weather.ToString() }

    static member SetStance(actorId: string, stance: SoldierStance) : PlayerCommandDto =
        { Kind = PlayerCommandKind.SetStance
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = stance.ToString() }

    static member SetSquadRoe(roe: SquadRoe) : PlayerCommandDto =
        { Kind = PlayerCommandKind.SetSquadRoe
          ActorId = ""
          Destination = Vec3.zero
          TargetId = roe.ToString() }

type SimEventKind =
    | SoldierArrived = 0
    | ShotFired = 1
    | ActorDamaged = 2
    | ActorDowned = 3
    | PatrolRouted = 4
    | SquadDefeated = 5
    | BergensCached = 6
    | AllyRevived = 7
    | SquadExtracted = 8
    | LootCollected = 9
    | BergensRetrieved = 10
    | SquadRetreatedMapEdge = 11
    | RunnerEscaped = 12
    | QrfTriggered = 13
    | SquadScatteredByQrf = 14
    | RelayRigged = 15

[<Struct>]
type SimEventDto =
    { Kind: SimEventKind
      ActorId: string
      TargetId: string
      Position: Vec3
      TargetPosition: Vec3
      Hit: bool
      Damage: int
      RemainingHp: int }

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
        canRigRelay: bool
    ) =
    new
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
            qrfRemainingSeconds: float32
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            canExtract,
            lootNodes,
            cachedBergenLoot,
            trackAmmo,
            enablePatrolRunners,
            escapedRunnerIds,
            isQrfEnabled,
            hasQrfTimer,
            qrfRemainingSeconds,
            false,
            false,
            false)
    new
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
            escapedRunnerIds: string[]
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            canExtract,
            lootNodes,
            cachedBergenLoot,
            trackAmmo,
            enablePatrolRunners,
            escapedRunnerIds,
            false,
            false,
            0.0f)
    new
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
            trackAmmo: bool
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            canExtract,
            lootNodes,
            cachedBergenLoot,
            trackAmmo,
            false,
            Array.empty)

    new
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
            cachedBergenLoot: SupplyBundleDto[]
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            canExtract,
            lootNodes,
            cachedBergenLoot,
            false)

    new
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
            canExtract: bool
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            canExtract,
            Array.empty,
            Array.empty)

    new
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
            patrolFallbackState: PatrolFallbackState
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            patrolFallbackState,
            hasBergenCache && isPatrolRouted && outcome = MissionOutcomeKind.InProgress)

    new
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
            campfirePosition: Vec3
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            patrolGoal,
            hasCampfire,
            campfirePosition,
            PatrolFallbackState.NotTriggered)

    new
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
            roe: SquadRoe
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            roe,
            PatrolGoalKind.WaypointPatrol,
            false,
            Vec3.zero)

    new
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
            effectiveSightRange: float32
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            weather,
            effectiveSightRange,
            SquadRoe.WeaponsFree)

    new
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
            drone: DroneSnapshotDto
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            drone,
            WeatherCondition.Clear,
            Simulation.DefaultMaxSightRange)

    new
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
            lostSoldierIds: string[]
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            extractedSoldierIds,
            lostSoldierIds,
            DroneSnapshotDto.Empty)

    new
        (
            elapsedSeconds: float32,
            soldiers: SoldierSnapshotDto[],
            patrol: PatrolMemberSnapshotDto[],
            isPatrolRouted: bool,
            outcome: MissionOutcomeKind,
            patrolRetreatExit: Vec3,
            hasBergenCache: bool,
            bergenCachePosition: Vec3,
            firstAidKits: int
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            firstAidKits,
            Array.empty,
            Array.empty,
            DroneSnapshotDto.Empty)

    new
        (
            elapsedSeconds: float32,
            soldiers: SoldierSnapshotDto[],
            patrol: PatrolMemberSnapshotDto[],
            isPatrolRouted: bool,
            outcome: MissionOutcomeKind,
            patrolRetreatExit: Vec3,
            hasBergenCache: bool,
            bergenCachePosition: Vec3
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            hasBergenCache,
            bergenCachePosition,
            Combat.DefaultFirstAidKits,
            Array.empty,
            Array.empty)

    new
        (
            elapsedSeconds: float32,
            soldiers: SoldierSnapshotDto[],
            patrol: PatrolMemberSnapshotDto[],
            isPatrolRouted: bool,
            outcome: MissionOutcomeKind,
            patrolRetreatExit: Vec3
        ) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            isPatrolRouted,
            outcome,
            patrolRetreatExit,
            false,
            Vec3.zero,
            Combat.DefaultFirstAidKits)

    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            patrol,
            false,
            MissionOutcomeKind.InProgress,
            Vec3.zero,
            false,
            Vec3.zero,
            Combat.DefaultFirstAidKits)

    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[]) =
        SimulationSnapshotDto(
            elapsedSeconds,
            soldiers,
            Array.empty,
            false,
            MissionOutcomeKind.InProgress,
            Vec3.zero,
            false,
            Vec3.zero,
            Combat.DefaultFirstAidKits)

    member _.ElapsedSeconds = elapsedSeconds
    member _.Soldiers = soldiers

    member _.Patrol =
        if isNull (box patrol) then Array.empty else patrol

    member _.IsPatrolRouted = isPatrolRouted
    member _.Outcome = outcome
    member _.PatrolRetreatExit = patrolRetreatExit
    member _.HasBergenCache = hasBergenCache
    member _.BergenCachePosition = bergenCachePosition
    member _.FirstAidKits = firstAidKits

    member _.ExtractedSoldierIds =
        if isNull (box extractedSoldierIds) then Array.empty else extractedSoldierIds

    member _.LostSoldierIds =
        if isNull (box lostSoldierIds) then Array.empty else lostSoldierIds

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

    member _.EscapedRunnerIds =
        if isNull (box escapedRunnerIds) then Array.empty else escapedRunnerIds

    member _.IsQrfEnabled = isQrfEnabled
    member _.HasQrfTimer = hasQrfTimer
    member _.QrfRemainingSeconds = qrfRemainingSeconds
    member _.HasCommsRelay = hasCommsRelay
    member _.IsRelayRigged = isRelayRigged
    member _.CanRigRelay = canRigRelay

type StepResultDto(state: SimulationState, snapshot: SimulationSnapshotDto, events: SimEventDto[]) =
    member _.State = state
    member _.Snapshot = snapshot
    member _.Events = events

type OperationOutcomeKind =
    | Active = 0
    | Victory = 1
    | Defeat = 2

[<Struct>]
type PersistentSoldierSnapshotDto =
    { Id: string
      Hp: int
      RevivedCap: int
      IsDead: bool
      EquippedCalibre: RifleCalibre
      Food: float32
      Hydration: float32
      Warmth: float32
      Dryness: float32
      MedicalRestDays: int }
    member this.MaxStamina =
        Readiness.maxStamina
            { Food = this.Food
              Hydration = this.Hydration
              Warmth = this.Warmth
              Dryness = this.Dryness }
    member this.AccuracyMultiplier =
        Readiness.accuracyMultiplier
            { Food = this.Food
              Hydration = this.Hydration
              Warmth = this.Warmth
              Dryness = this.Dryness }

[<Struct>]
type HideoutDayPlanPreviewDto =
    { FuelCost: int
      RationsCost: int
      MedsCost: int
      CompromiseDelta: int
      ProjectedCompromise: int
      CanCookHotMeal: bool
      CanDryKit: bool
      CanChargeDrone: bool
      CanTreatSoldiers: bool[]
      TreatSoldiersChecked: bool[]
      SelectedRadioMode: RadioMode }

type OperationSnapshotDto
    (
        day: int,
        maxDays: int,
        firstAidKits: int,
        weather: WeatherCondition,
        targetSiteName: string,
        outcome: OperationOutcomeKind,
        roster: PersistentSoldierSnapshotDto[],
        supplies: SupplyStock,
        availableRifles545: int,
        parishAlert: int,
        hideoutCompromise: int,
        expectedPatrolCount: int,
        expectedQrfSeconds: int,
        droneCharge: float32,
        hasRadioWeatherIntel: bool,
        hasRadioPatrolIntel: bool,
        expectedPatrolGoal: PatrolGoalKind,
        expectedPatrolHp: int,
        relocationCarryCap: int,
        currentBulkSupplyUnits: int,
        wasForcedBugOut: bool,
        targetSite: RaidSiteKind,
        targetSiteContainers: LootNodeSnapshotDto[]
    ) =
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int,
            relocationCarryCap: int,
            currentBulkSupplyUnits: int,
            wasForcedBugOut: bool,
            targetSite: RaidSiteKind
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            relocationCarryCap,
            currentBulkSupplyUnits,
            wasForcedBugOut,
            targetSite,
            Array.empty)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int,
            relocationCarryCap: int,
            currentBulkSupplyUnits: int,
            wasForcedBugOut: bool
        ) =
        let inferredSite =
            if not (isNull targetSiteName)
               && targetSiteName.Contains("Roadside", StringComparison.OrdinalIgnoreCase) then
                RaidSiteKind.RoadsideRelay
            else
                RaidSiteKind.Farmstead

        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            relocationCarryCap,
            currentBulkSupplyUnits,
            wasForcedBugOut,
            inferredSite)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32,
            hasRadioWeatherIntel: bool,
            hasRadioPatrolIntel: bool,
            expectedPatrolGoal: PatrolGoalKind,
            expectedPatrolHp: int
        ) =
        let livingCount, natoCount, ruCount =
            if isNull (box roster) then
                0, 0, 0
            else
                roster
                |> Array.fold
                    (fun (total, nato, ru) s ->
                        if not s.IsDead && s.Hp > 0 then
                            match s.EquippedCalibre with
                            | RifleCalibre.Ru545 -> total + 1, nato, ru + 1
                            | _ -> total + 1, nato + 1, ru
                        else
                            total, nato, ru)
                    (0, 0, 0)
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            hasRadioWeatherIntel,
            hasRadioPatrolIntel,
            expectedPatrolGoal,
            expectedPatrolHp,
            Logistics.hideoutRelocationCarryLimit livingCount,
            Logistics.countBulkSupplyUnitsForCounts natoCount ruCount supplies,
            false)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int,
            droneCharge: float32
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            droneCharge,
            true,
            true,
            PatrolGoalKind.Bivouac,
            60)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int,
            parishAlert: int,
            hideoutCompromise: int,
            expectedPatrolCount: int,
            expectedQrfSeconds: int
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            parishAlert,
            hideoutCompromise,
            expectedPatrolCount,
            expectedQrfSeconds,
            1.0f)
    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock,
            availableRifles545: int
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            availableRifles545,
            0,
            0,
            6,
            120)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[],
            supplies: SupplyStock
        ) =
        let assignedRu545 =
            if isNull (box roster) then
                0
            else
                roster
                |> Array.sumBy (fun s ->
                    if not s.IsDead && s.Hp > 0 && s.EquippedCalibre = RifleCalibre.Ru545 then 1 else 0)
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            supplies,
            max 0 (supplies.Rifles545 - assignedRu545),
            0,
            0,
            6,
            120)

    new
        (
            day: int,
            maxDays: int,
            firstAidKits: int,
            weather: WeatherCondition,
            targetSiteName: string,
            outcome: OperationOutcomeKind,
            roster: PersistentSoldierSnapshotDto[]
        ) =
        OperationSnapshotDto(
            day,
            maxDays,
            firstAidKits,
            weather,
            targetSiteName,
            outcome,
            roster,
            { Logistics.emptySupplyStock with Meds = max 0 firstAidKits },
            0,
            0,
            0,
            6,
            120)

    member _.Day = day
    member _.MaxDays = maxDays
    member _.FirstAidKits = firstAidKits
    member _.Weather = weather
    member _.TargetSiteName = targetSiteName
    member _.TargetSiteKind = targetSite
    member _.Outcome = outcome
    member _.Roster = if isNull (box roster) then Array.empty else roster
    member _.Supplies = supplies
    member _.Rations = supplies.Rations
    member _.Fuel = supplies.Fuel
    member _.Meds = supplies.Meds
    member _.DroneBatteries = supplies.DroneBatteries
    member _.Ammo556 = supplies.Ammo556
    member _.Ammo545 = supplies.Ammo545
    member _.Rifles545 = supplies.Rifles545
    member _.AvailableRifles545 = max 0 availableRifles545
    member _.ParishAlert = Math.Clamp(parishAlert, 0, 100)
    member _.HideoutCompromise = Math.Clamp(hideoutCompromise, 0, 100)
    member _.ExpectedPatrolCount = max 0 expectedPatrolCount
    member _.ExpectedQrfSeconds = max 0 expectedQrfSeconds
    member _.DroneCharge = Math.Clamp(droneCharge, 0.0f, 1.0f)
    member _.HasRadioWeatherIntel = hasRadioWeatherIntel
    member _.HasRadioPatrolIntel = hasRadioPatrolIntel
    member _.ExpectedPatrolGoal = expectedPatrolGoal
    member _.ExpectedPatrolHp = max 0 expectedPatrolHp
    member _.RelocationCarryCap = max 0 relocationCarryCap
    member _.CurrentBulkSupplyUnits = max 0 currentBulkSupplyUnits
    member _.WasForcedBugOut = wasForcedBugOut
    member _.DemolitionParts = max 0 supplies.DemolitionParts
    member _.RelayCodes = max 0 supplies.RelayCodes
    member _.IsDemolitionReady = supplies.DemolitionParts >= 1 && supplies.RelayCodes >= 1
    member _.TargetSiteContainers =
        if isNull (box targetSiteContainers) then Array.empty else targetSiteContainers
    member _.TargetSiteRemainingContainerCount =
        if isNull (box targetSiteContainers) then
            0
        else
            targetSiteContainers
            |> Array.sumBy (fun c ->
                if not (isNull (box c.Contents)) && c.Contents.Length > 0 then 1 else 0)
    member _.TargetSiteTotalContainerCount =
        if isNull (box targetSiteContainers) then 0 else targetSiteContainers.Length

[<Struct>]
type CameraRigConfigDto =
    { YawDegrees: float32
      PanSpeed: float32
      ZoomStep: float32
      MinOrthoSize: float32
      MaxOrthoSize: float32
      Bounds: MapBounds }

module Interop =
    module CameraMath =
        let DefaultConfig () : CameraRigConfigDto =
            { YawDegrees = 45.0f
              PanSpeed = 18.0f
              ZoomStep = 2.0f
              MinOrthoSize = 8.0f
              MaxOrthoSize = 40.0f
              Bounds = MapBounds.create -28.0f 28.0f -28.0f 28.0f }

        let StepPan
            (target: Vec3)
            (screenInput: Vec2)
            (yawDegrees: float32)
            (panSpeed: float32)
            (deltaSeconds: float32)
            (bounds: MapBounds)
            : Vec3 =
            let clamped = MapBounds.clampXZ bounds target
            if deltaSeconds <= 0.0f || panSpeed <= 0.0f || Vec2.lengthSq screenInput <= 1e-6f then
                clamped
            else
                let dir = Vec2.normalize screenInput
                let yawRad = yawDegrees * (MathF.PI / 180.0f)
                let cosY = MathF.Cos(yawRad)
                let sinY = MathF.Sin(yawRad)
                let deltaX = (dir.X * cosY - dir.Y * sinY) * panSpeed * deltaSeconds
                let deltaZ = (-dir.X * sinY - dir.Y * cosY) * panSpeed * deltaSeconds
                let next = Vec3.create (clamped.X + deltaX) target.Y (clamped.Z + deltaZ)
                MapBounds.clampXZ bounds next

        let StepZoom
            (currentOrthoSize: float32)
            (zoomDelta: float32)
            (minOrthoSize: float32)
            (maxOrthoSize: float32)
            : float32 =
            let lo = MathF.Min(minOrthoSize, maxOrthoSize)
            let hi = MathF.Max(minOrthoSize, maxOrthoSize)
            Math.Clamp(currentOrthoSize + zoomDelta, lo, hi)
    let DefaultConfig () : ScenarioConfigDto =
        { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
          ArrivalRadius = Simulation.DefaultArrivalRadius
          Spawns =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |] }

    let DefaultPatrolConfig () : PatrolScenarioConfigDto =
        let baseConfig = DefaultConfig()
        { BaseMoveSpeed = baseConfig.BaseMoveSpeed
          ArrivalRadius = baseConfig.ArrivalRadius
          MaxSightRange = Simulation.DefaultMaxSightRange
          Soldiers = baseConfig.Spawns
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 9.5f 0.0f -10.0f }
               { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -4.0f }
               { Id = "patrol-3"; Position = Vec3.create -13.0f 0.0f -6.0f }
               { Id = "patrol-4"; Position = Vec3.create -4.5f 0.0f -14.5f }
               { Id = "patrol-5"; Position = Vec3.create -3.0f 0.0f -15.0f }
               { Id = "patrol-6"; Position = Vec3.create -1.8f 0.0f -14.5f } |] }

    let DefaultCombatConfig () : CombatScenarioConfigDto =
        let patrolConfig = DefaultPatrolConfig()
        { BaseMoveSpeed = patrolConfig.BaseMoveSpeed
          ArrivalRadius = patrolConfig.ArrivalRadius
          MaxSightRange = patrolConfig.MaxSightRange
          WeaponRange = Combat.DefaultWeaponRange
          WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
          WeaponDamage = Combat.DefaultWeaponDamage
          Seed = DeterministicRng.DefaultSeed
          Soldiers = patrolConfig.Soldiers
          Patrol = patrolConfig.Patrol }

    let DefaultPatrolAiConfig () : PatrolAiScenarioConfigDto =
        let combatConfig = DefaultCombatConfig()
        { BaseMoveSpeed = combatConfig.BaseMoveSpeed
          ArrivalRadius = combatConfig.ArrivalRadius
          MaxSightRange = combatConfig.MaxSightRange
          WeaponRange = combatConfig.WeaponRange
          WeaponCooldownSeconds = combatConfig.WeaponCooldownSeconds
          WeaponDamage = combatConfig.WeaponDamage
          Seed = combatConfig.Seed
          PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
          Soldiers = combatConfig.Soldiers
          Patrol =
            [| { Id = "patrol-1"
                 Position = Vec3.create 9.5f 0.0f -10.0f
                 Waypoints =
                    [| Vec3.create 4.0f 0.0f -8.5f
                       Vec3.create 9.5f 0.0f -12.0f
                       Vec3.create 9.5f 0.0f -10.0f |] }
               { Id = "patrol-2"
                 Position = Vec3.create 12.0f 0.0f -4.0f
                 Waypoints =
                    [| Vec3.create 9.0f 0.0f -2.0f
                       Vec3.create 12.0f 0.0f -7.0f
                       Vec3.create 12.0f 0.0f -4.0f |] }
               { Id = "patrol-3"
                 Position = Vec3.create -13.0f 0.0f -6.0f
                 Waypoints =
                    [| Vec3.create -9.0f 0.0f -8.0f
                       Vec3.create -13.0f 0.0f -10.0f
                       Vec3.create -13.0f 0.0f -6.0f |] }
               { Id = "patrol-4"
                 Position = Vec3.create -4.5f 0.0f -14.5f
                 Waypoints =
                    [| Vec3.create -5.2f 0.0f -18.5f
                       Vec3.create -4.5f 0.0f -18.5f
                       Vec3.create -4.5f 0.0f -14.5f |] }
               { Id = "patrol-5"
                 Position = Vec3.create -3.0f 0.0f -15.0f
                 Waypoints =
                    [| Vec3.create -3.0f 0.0f -19.0f
                       Vec3.create -3.8f 0.0f -16.5f
                       Vec3.create -3.0f 0.0f -15.0f |] }
               { Id = "patrol-6"
                 Position = Vec3.create -2.0f 0.0f -14.5f
                 Waypoints =
                    [| Vec3.create -2.2f 0.0f -18.5f
                       Vec3.create -3.0f 0.0f -18.5f
                       Vec3.create -2.0f 0.0f -14.5f |] } |] }

    let DefaultSurvivalConfig () : SurvivalScenarioConfigDto =
        let patrolAiConfig = DefaultPatrolAiConfig()
        { BaseMoveSpeed = patrolAiConfig.BaseMoveSpeed
          ArrivalRadius = patrolAiConfig.ArrivalRadius
          MaxSightRange = patrolAiConfig.MaxSightRange
          WeaponRange = patrolAiConfig.WeaponRange
          WeaponCooldownSeconds = patrolAiConfig.WeaponCooldownSeconds
          WeaponDamage = patrolAiConfig.WeaponDamage
          Seed = patrolAiConfig.Seed
          PatrolRetreatExit = patrolAiConfig.PatrolRetreatExit
          StartCarryingBergens = true
          FirstAidKits = Combat.DefaultFirstAidKits
          Soldiers = patrolAiConfig.Soldiers
          Patrol = patrolAiConfig.Patrol }

    let private toPatrolSpawnDto (p: PatrolSpawnConfig) : PatrolAiSpawnDto =
        { Id = ActorId.value p.Id
          Position = p.SpawnPosition
          Waypoints = List.toArray p.Waypoints }

    let private createSiteConfigForGoal (site: RaidSiteId) (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        let soldierSlots, retreatExit, bivouacSpawns, sweepSpawns, campfirePos =
            match site with
            | Farmstead ->
                Simulation.FarmsteadSoldierSlots,
                Simulation.DefaultPatrolRetreatExit,
                Simulation.FarmsteadBivouacPatrolSpawns,
                Simulation.FarmsteadVillageSweepPatrolSpawns,
                Simulation.DefaultCampfirePosition
            | RoadsideRelay ->
                Simulation.RoadsideRelaySoldierSlots,
                Simulation.RoadsideRelayRetreatExit,
                Simulation.RoadsideRelayBivouacPatrolSpawns,
                Simulation.RoadsideRelayVillageSweepPatrolSpawns,
                Simulation.RoadsideRelayCampfirePosition

        let soldiers : SoldierSpawnDto[] =
            soldierSlots
            |> List.map (fun (slot: SoldierSpawnConfig) ->
                { SoldierSpawnDto.Id = ActorId.value slot.Id
                  Position = slot.SpawnPosition })
            |> List.toArray

        let patrol, patrolGoal, hasCampfire, dwellSeconds =
            match goal with
            | PatrolGoalKind.WaypointPatrol ->
                match site with
                | Farmstead ->
                    [| { Id = "patrol-1"
                         Position = Vec3.create 2.0f 0.0f -18.5f
                         Waypoints =
                            [| Vec3.create 1.5f 0.0f -17.5f
                               Vec3.create 4.0f 0.0f -19.5f
                               Vec3.create 2.0f 0.0f -18.5f |] }
                       { Id = "patrol-2"
                         Position = Vec3.create 13.0f 0.0f -20.5f
                         Waypoints =
                            [| Vec3.create 12.5f 0.0f -18.5f
                               Vec3.create 15.0f 0.0f -21.5f
                               Vec3.create 8.5f 0.0f -21.0f |] }
                       { Id = "patrol-3"
                         Position = Vec3.create -10.5f 0.0f -18.5f
                         Waypoints =
                            [| Vec3.create -8.5f 0.0f -17.5f
                               Vec3.create -12.5f 0.0f -20.5f
                               Vec3.create -10.5f 0.0f -18.5f |] }
                       { Id = "patrol-4"
                         Position = Vec3.create -3.5f 0.0f -17.5f
                         Waypoints =
                            [| Vec3.create -5.0f 0.0f -20.5f
                               Vec3.create -1.0f 0.0f -20.5f
                               Vec3.create -3.5f 0.0f -17.5f |] }
                       { Id = "patrol-5"
                         Position = Vec3.create 1.5f 0.0f -20.0f
                         Waypoints =
                            [| Vec3.create 2.5f 0.0f -22.5f
                               Vec3.create -1.5f 0.0f -22.0f
                               Vec3.create 1.5f 0.0f -20.0f |] }
                       { Id = "patrol-6"
                         Position = Vec3.create 8.5f 0.0f -21.0f
                         Waypoints =
                            [| Vec3.create 5.5f 0.0f -22.5f
                               Vec3.create 11.5f 0.0f -22.0f
                               Vec3.create 8.5f 0.0f -21.0f |] } |],
                    PatrolGoalKind.WaypointPatrol,
                    false,
                    0.0f
                | RoadsideRelay ->
                    sweepSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                    PatrolGoalKind.WaypointPatrol,
                    false,
                    0.0f
            | PatrolGoalKind.VillageSweep ->
                sweepSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                PatrolGoalKind.VillageSweep,
                false,
                Simulation.DefaultWaypointDwellSeconds
            | _ ->
                bivouacSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                PatrolGoalKind.Bivouac,
                true,
                Simulation.DefaultWaypointDwellSeconds

        { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
          ArrivalRadius = Simulation.DefaultArrivalRadius
          MaxSightRange = Simulation.DefaultMaxSightRange
          WeaponRange = Combat.DefaultWeaponRange
          WeaponCooldownSeconds = 1.15f
          SoldierWeaponCooldownSeconds = 0.55f
          WeaponDamage = 35
          PatrolWeaponDamage = 10
          PatrolHp = 60
          Seed = DeterministicRng.DefaultSeed
          PatrolRetreatExit = retreatExit
          StartCarryingBergens = true
          FirstAidKits = Combat.DefaultFirstAidKits
          DroneOperatorId = "soldier-1"
          InitialWeather = WeatherCondition.Clear
          InitialRoe = SquadRoe.WeaponsTight
          PatrolGoal = patrolGoal
          HasCampfire = hasCampfire
          CampfirePosition = if hasCampfire then campfirePos else Vec3.zero
          WaypointDwellSeconds = dwellSeconds
          AllowOpenExtraction = false
          TrackAmmo = false
          EnablePatrolRunners = false
          EnableQrfTimer = false
          QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds
          Soldiers = soldiers
          Patrol = patrol }

    let CreateSlice1ConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        createSiteConfigForGoal Farmstead goal

    let DefaultSlice1Config () : Slice1ScenarioConfigDto =
        CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac

    let CreateRoadsideRelayConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        createSiteConfigForGoal RoadsideRelay goal

    let DefaultRoadsideRelayConfig () : Slice1ScenarioConfigDto =
        CreateRoadsideRelayConfigForGoal PatrolGoalKind.VillageSweep

    let private toSupplyBundleDto (bundle: SupplyBundle) : SupplyBundleDto =
        { Kind = bundle.Kind
          WeightClass = Logistics.classifyWeight bundle.Kind
          Quantity = bundle.Quantity }

    let private toLootNodeSnapshotDto (node: LootNode) : LootNodeSnapshotDto =
        { Id = NodeId.value node.Id
          Kind = node.Kind
          Position = node.Position
          Label = node.Label
          Contents = node.Contents |> List.map toSupplyBundleDto |> List.toArray
          SearchDurationSeconds = node.SearchDurationSeconds }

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

                let isSearching, isRigging, activeNodeId, remainingSec, durationSec =
                    match soldier.ActiveInteraction with
                    | Some(Searching(nodeId, rem, total)) -> true, false, NodeId.value nodeId, rem, total
                    | Some(RiggingRelay(nodeId, rem, total)) -> false, true, NodeId.value nodeId, rem, total
                    | None -> false, false, "", 0.0f, 0.0f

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
                  AccuracyMultiplier = Readiness.accuracyMultiplier soldier.Readiness
                  OrderKind = orderKind
                  MoveTarget = moveTarget
                  AttackTargetId = attackTargetId
                  ReviveTargetId = reviveTargetId
                  InteractTargetId = interactTargetId
                  IsSearching = isSearching
                  IsRigging = isRigging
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
                  AmmoRounds = soldier.AmmoRounds })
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
                  KnownThreatPosition = knownThreatPos })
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
        let canExtract =
            hasBergenCache
            && (state.AllowOpenExtraction || state.IsPatrolRouted)
            && outcomeKind = MissionOutcomeKind.InProgress

        let lootNodeDtos =
            state.LootNodes
            |> Map.toSeq
            |> Seq.map (snd >> toLootNodeSnapshotDto)
            |> Seq.toArray

        let cachedLootDtos =
            state.CachedBergenLoot
            |> List.map toSupplyBundleDto
            |> List.toArray

        let hasQrfTimer, qrfRemainingSeconds =
            match state.QrfRemainingSeconds with
            | Some remaining -> true, max 0.0f remaining
            | None -> false, 0.0f

        let hasCommsRelay =
            state.LootNodes |> Map.exists (fun _ node -> node.Kind = LootNodeKind.CommsRelay)

        let canRigRelay = Simulation.canRigRelay state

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
            canRigRelay)

    let private toCommandList (commands: IReadOnlyList<PlayerCommandDto>) : PlayerCommand list =
        if isNull commands then
            []
        else
            [ for i in 0 .. commands.Count - 1 do
                  let c = commands.[i]
                  match c.Kind with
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

    let private toSoldierSpawns (soldiers: SoldierSpawnDto[]) : SoldierSpawnConfig list =
        if isNull (box soldiers) then
            []
        else
            soldiers
            |> Array.map (fun s -> { SoldierSpawnConfig.Id = ActorId s.Id; SpawnPosition = s.Position })
            |> Array.toList

    let private toPatrolAiSpawns (patrol: PatrolAiSpawnDto[]) : PatrolSpawnConfig list =
        if isNull (box patrol) then
            []
        else
            patrol
            |> Array.map (fun p ->
                let waypoints =
                    if isNull (box p.Waypoints) then [] else Array.toList p.Waypoints
                { PatrolSpawnConfig.Id = ActorId p.Id
                  SpawnPosition = p.Position
                  Waypoints = waypoints })
            |> Array.toList

    let CreateScenario (config: ScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = Simulation.DefaultMaxSightRange
              WeaponRange = Combat.DefaultWeaponRange
              WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
              WeaponDamage = Combat.DefaultWeaponDamage
              Seed = DeterministicRng.DefaultSeed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Spawns
              PatrolSpawns = []
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreatePatrolScenario (config: PatrolScenarioConfigDto) : SimulationState =
        let patrolSpawns : PatrolSpawnConfig list =
            if isNull (box config.Patrol) then
                []
            else
                config.Patrol
                |> Array.map (fun p ->
                    { PatrolSpawnConfig.Id = ActorId p.Id
                      SpawnPosition = p.Position
                      Waypoints = [] })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = Combat.DefaultWeaponRange
              WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
              WeaponDamage = Combat.DefaultWeaponDamage
              Seed = DeterministicRng.DefaultSeed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = patrolSpawns
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateCombatScenario (config: CombatScenarioConfigDto) : SimulationState =
        let patrolSpawns : PatrolSpawnConfig list =
            if isNull (box config.Patrol) then
                []
            else
                config.Patrol
                |> Array.map (fun p ->
                    { PatrolSpawnConfig.Id = ActorId p.Id
                      SpawnPosition = p.Position
                      Waypoints = [] })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = patrolSpawns
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreatePatrolAiScenario (config: PatrolAiScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = toPatrolAiSpawns config.Patrol
              PatrolRetreatExit = config.PatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateSurvivalScenario (config: SurvivalScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = config.StartCarryingBergens
              SeedRaidLoot = false
              FirstAidKits = max 0 config.FirstAidKits
              DroneOperatorId = Some (ActorId "soldier-1")
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = toPatrolAiSpawns config.Patrol
              PatrolRetreatExit = config.PatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateSlice1Scenario (config: Slice1ScenarioConfigDto) : SimulationState =
        let droneOp =
            if String.IsNullOrWhiteSpace config.DroneOperatorId then
                None
            else
                Some(ActorId config.DroneOperatorId)
        let weather =
            if Enum.IsDefined(typeof<WeatherCondition>, config.InitialWeather) then
                config.InitialWeather
            else
                WeatherCondition.Clear
        let roe =
            if Enum.IsDefined(typeof<SquadRoe>, config.InitialRoe) then
                config.InitialRoe
            else
                SquadRoe.WeaponsTight
        let state =
            Simulation.createScenario
                { BaseMoveSpeed = config.BaseMoveSpeed
                  ArrivalRadius = config.ArrivalRadius
                  MaxSightRange = config.MaxSightRange
                  WeaponRange = config.WeaponRange
                  WeaponCooldownSeconds = config.WeaponCooldownSeconds
                  WeaponDamage = config.WeaponDamage
                  Seed = config.Seed
                  StartCarryingBergens = config.StartCarryingBergens
                  SeedRaidLoot = false
                  FirstAidKits = max 0 config.FirstAidKits
                  DroneOperatorId = droneOp
                  Spawns = toSoldierSpawns config.Soldiers
                  PatrolSpawns = toPatrolAiSpawns config.Patrol
                  PatrolRetreatExit = config.PatrolRetreatExit
                  AllowOpenExtraction = config.AllowOpenExtraction
                  TrackAmmo = config.TrackAmmo
                  EnablePatrolRunners = config.EnablePatrolRunners
                  EnableQrfTimer = config.EnableQrfTimer
                  QrfTriggerDurationSeconds = config.QrfTriggerDurationSeconds }
        let soldierCooldown =
            if config.SoldierWeaponCooldownSeconds > 0.0f then
                config.SoldierWeaponCooldownSeconds
            else
                state.WeaponCooldownSeconds
        let patrolDamage =
            if config.PatrolWeaponDamage > 0 then
                config.PatrolWeaponDamage
            else
                state.WeaponDamage
        let patrolGoal =
            if Enum.IsDefined(typeof<PatrolGoalKind>, config.PatrolGoal) then
                config.PatrolGoal
            else
                PatrolGoalKind.WaypointPatrol
        let campfirePosition =
            if config.HasCampfire then Some config.CampfirePosition else None
        let dwellSeconds = max 0.0f config.WaypointDwellSeconds
        let tunedPatrol =
            Simulation.tunePatrolForGoal
                state.ArrivalRadius
                patrolGoal
                campfirePosition
                config.PatrolHp
                state.Patrol
        { state with
            Weather = weather
            Roe = roe
            SoldierWeaponCooldownSeconds = soldierCooldown
            PatrolWeaponDamage = patrolDamage
            PatrolGoal = patrolGoal
            CampfirePosition = campfirePosition
            WaypointDwellSeconds = dwellSeconds
            Patrol = tunedPatrol }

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
            |> List.map (fun ev ->
                match ev with
                | SoldierArrived(actorId, pos) ->
                    { Kind = SimEventKind.SoldierArrived
                      ActorId = ActorId.value actorId
                      TargetId = ""
                      Position = pos
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | ShotFired(shooterId, targetId, shooterPos, targetPos, hit) ->
                    { Kind = SimEventKind.ShotFired
                      ActorId = ActorId.value shooterId
                      TargetId = ActorId.value targetId
                      Position = shooterPos
                      TargetPosition = targetPos
                      Hit = hit
                      Damage = 0
                      RemainingHp = 0 }
                | ActorDamaged(targetId, attackerId, damage, remainingHp, pos) ->
                    { Kind = SimEventKind.ActorDamaged
                      ActorId = ActorId.value targetId
                      TargetId = ActorId.value attackerId
                      Position = pos
                      TargetPosition = Vec3.zero
                      Hit = true
                      Damage = damage
                      RemainingHp = remainingHp }
                | ActorDowned(actorId, pos) ->
                    { Kind = SimEventKind.ActorDowned
                      ActorId = ActorId.value actorId
                      TargetId = ""
                      Position = pos
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | PatrolRouted ->
                    { Kind = SimEventKind.PatrolRouted
                      ActorId = ""
                      TargetId = ""
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | SquadDefeated ->
                    { Kind = SimEventKind.SquadDefeated
                      ActorId = ""
                      TargetId = ""
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | BergensCached(actorId, pos) ->
                    { Kind = SimEventKind.BergensCached
                      ActorId = ActorId.value actorId
                      TargetId = ""
                      Position = pos
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | BergensRetrieved(actorId, pos) ->
                    { Kind = SimEventKind.BergensRetrieved
                      ActorId = ActorId.value actorId
                      TargetId = ""
                      Position = pos
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = 0 }
                | LootCollected(actorId, nodeId, collectedCount) ->
                    { Kind = SimEventKind.LootCollected
                      ActorId = ActorId.value actorId
                      TargetId = NodeId.value nodeId
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = collectedCount > 0
                      Damage = collectedCount
                      RemainingHp = 0 }
                | AllyRevived(rescuerId, allyId, restoredHp) ->
                    { Kind = SimEventKind.AllyRevived
                      ActorId = ActorId.value rescuerId
                      TargetId = ActorId.value allyId
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = false
                      Damage = 0
                      RemainingHp = restoredHp }
                | SquadExtracted(extracted, lost) ->
                    { Kind = SimEventKind.SquadExtracted
                      ActorId = String.Join(",", extracted |> List.map ActorId.value)
                      TargetId = String.Join(",", lost |> List.map ActorId.value)
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = true
                      Damage = extracted.Length
                      RemainingHp = lost.Length }
                | SquadRetreatedMapEdge(retreated, lost) ->
                    { Kind = SimEventKind.SquadRetreatedMapEdge
                      ActorId = String.Join(",", retreated |> List.map ActorId.value)
                      TargetId = String.Join(",", lost |> List.map ActorId.value)
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = true
                      Damage = retreated.Length
                      RemainingHp = lost.Length }
                | RunnerEscaped(actorId, pos) ->
                    { Kind = SimEventKind.RunnerEscaped
                      ActorId = ActorId.value actorId
                      TargetId = String.Empty
                      Position = pos
                      TargetPosition = nextState.PatrolRetreatExit
                      Hit = true
                      Damage = 0
                      RemainingHp = 0 }
                | QrfTriggered durationSeconds ->
                    let rounded = int (MathF.Round(durationSeconds))
                    { Kind = SimEventKind.QrfTriggered
                      ActorId = ""
                      TargetId = ""
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = true
                      Damage = rounded
                      RemainingHp = rounded }
                | SquadScatteredByQrf(scattered, lost) ->
                    { Kind = SimEventKind.SquadScatteredByQrf
                      ActorId = String.Join(",", scattered |> List.map ActorId.value)
                      TargetId = String.Join(",", lost |> List.map ActorId.value)
                      Position = Vec3.zero
                      TargetPosition = Vec3.zero
                      Hit = true
                      Damage = scattered.Length
                      RemainingHp = lost.Length }
                | RelayRigged(actorId, nodeId) ->
                    let pos =
                        match Map.tryFind nodeId nextState.LootNodes with
                        | Some node -> node.Position
                        | None -> Vec3.zero
                    { Kind = SimEventKind.RelayRigged
                      ActorId = ActorId.value actorId
                      TargetId = NodeId.value nodeId
                      Position = pos
                      TargetPosition = pos
                      Hit = true
                      Damage = 0
                      RemainingHp = 0 })
            |> List.toArray

        StepResultDto(nextState, ToSnapshot nextState, eventDtos)

    let CreateNewOperation () : OperationState =
        Operation.createNew ()

    let BeginRaid (op: OperationState) : SimulationState =
        Operation.beginRaid op

    let ResolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        Operation.resolveRaid op raid

    let StepHideoutColdRest (op: OperationState) : OperationState =
        Operation.stepHideoutColdRest op

    let CreateHideoutDayPlan (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        { HideoutDayPlan.Empty with
            CookHotMeal = cookHotMeal
            DryKit = dryKit
            ChargeDrone = chargeDrone }

    let private normalizeRadioMode (mode: RadioMode) : RadioMode =
        if Enum.IsDefined(typeof<RadioMode>, mode) then mode else RadioMode.RadioOff

    let CreateHideoutDayPlanWithMedicalAndRadio
        (cookHotMeal: bool)
        (dryKit: bool)
        (chargeDrone: bool)
        (treatSoldierIds: IReadOnlyList<string>)
        (radioMode: RadioMode)
        : HideoutDayPlan =
        let treatList =
            if isNull treatSoldierIds then
                []
            else
                [ for i in 0 .. treatSoldierIds.Count - 1 do
                      let raw = treatSoldierIds.[i]
                      if not (String.IsNullOrWhiteSpace raw) then
                          yield ActorId raw ]
                |> List.distinct
        { CookHotMeal = cookHotMeal
          DryKit = dryKit
          ChargeDrone = chargeDrone
          TreatSoldierIds = treatList
          RadioMode = normalizeRadioMode radioMode }

    let SetPlanStoveTasks (plan: HideoutDayPlan) (cookHotMeal: bool) (dryKit: bool) (chargeDrone: bool) : HideoutDayPlan =
        { plan with
            CookHotMeal = cookHotMeal
            DryKit = dryKit
            ChargeDrone = chargeDrone }

    let SetPlanTreatSoldier (plan: HideoutDayPlan) (actorId: string) (enabled: bool) : HideoutDayPlan =
        if String.IsNullOrWhiteSpace actorId then
            plan
        else
            let target = ActorId actorId
            let nextTreatIds =
                if enabled then
                    if List.contains target plan.TreatSoldierIds then
                        plan.TreatSoldierIds
                    else
                        plan.TreatSoldierIds @ [ target ]
                else
                    plan.TreatSoldierIds |> List.filter (fun id -> id <> target)
            { plan with TreatSoldierIds = nextTreatIds }

    let SetPlanRadioMode (plan: HideoutDayPlan) (radioMode: RadioMode) : HideoutDayPlan =
        { plan with RadioMode = normalizeRadioMode radioMode }

    let StepHideoutDay (plan: HideoutDayPlan) (op: OperationState) : OperationState =
        Operation.stepHideoutDay plan op

    let RelocateHideout (op: OperationState) : OperationState =
        Operation.relocateHideout op

    let private previewPlanValues
        (fuel: int)
        (rations: int)
        (meds: int)
        (compromise: int)
        (isActive: bool)
        (rosterEligibility: (ActorId * bool) list)
        (plan: HideoutDayPlan)
        : HideoutDayPlanPreviewDto =
        let normalizedMode = normalizeRadioMode plan.RadioMode
        if not isActive then
            let n = rosterEligibility.Length
            { FuelCost = 0
              RationsCost = 0
              MedsCost = 0
              CompromiseDelta = 0
              ProjectedCompromise = Math.Clamp(compromise, 0, 100)
              CanCookHotMeal = false
              CanDryKit = false
              CanChargeDrone = false
              CanTreatSoldiers = Array.create n false
              TreatSoldiersChecked = Array.create n false
              SelectedRadioMode = normalizedMode }
        else
            let safeFuel = max 0 fuel
            let safeRations = max 0 rations
            let safeMeds = max 0 meds
            let eligibilityMap = Map.ofList rosterEligibility
            let eval = Operation.evaluatePlanWithEligibility safeFuel safeRations safeMeds eligibilityMap { plan with RadioMode = normalizedMode }
            let remainingFuel = max 0 (safeFuel - eval.FuelCost)
            let remainingMeds = max 0 (safeMeds - eval.MedsCost)
            let treatedSet = Set.ofList eval.ExecutedTreatSoldierIds
            let canTreat =
                rosterEligibility
                |> List.map (fun (id, eligible) ->
                    eligible && (Set.contains id treatedSet || remainingMeds >= 1))
                |> List.toArray
            let treatChecked =
                rosterEligibility
                |> List.map (fun (id, _) -> Set.contains id treatedSet)
                |> List.toArray
            { FuelCost = eval.FuelCost
              RationsCost = eval.RationsCost
              MedsCost = eval.MedsCost
              CompromiseDelta = eval.CompromiseDelta
              ProjectedCompromise = Math.Clamp(compromise + eval.CompromiseDelta, 0, 100)
              CanCookHotMeal = safeRations >= 1 && (eval.ExecutedCookHotMeal || remainingFuel >= 1)
              CanDryKit = eval.ExecutedDryKit || remainingFuel >= 1
              CanChargeDrone = eval.ExecutedChargeDrone || remainingFuel >= 1
              CanTreatSoldiers = canTreat
              TreatSoldiersChecked = treatChecked
              SelectedRadioMode = normalizedMode }

    let PreviewHideoutDayPlan (plan: HideoutDayPlan) (op: OperationState) : HideoutDayPlanPreviewDto =
        let rosterEligibility =
            Simulation.FarmsteadSoldierSlots
            |> List.choose (fun slot ->
                Map.tryFind slot.Id op.Roster
                |> Option.map (fun s -> s.Id, Operation.isSoldierEligibleForMedicalRest s))
        previewPlanValues
            op.Supplies.Fuel
            op.Supplies.Rations
            op.Supplies.Meds
            op.HideoutCompromise
            (op.Outcome = OperationOutcome.OperationActive)
            rosterEligibility
            plan

    let PreviewHideoutDayPlanFromSnapshot
        (plan: HideoutDayPlan)
        (snapshot: OperationSnapshotDto)
        : HideoutDayPlanPreviewDto =
        if isNull (box snapshot) then
            previewPlanValues 0 0 0 0 false [] plan
        else
            let rosterEligibility =
                snapshot.Roster
                |> Array.map (fun s ->
                    let eligible = not s.IsDead && s.Hp > 0 && (s.Hp < 100 || s.RevivedCap < 100)
                    ActorId s.Id, eligible)
                |> Array.toList
            previewPlanValues
                snapshot.Fuel
                snapshot.Rations
                snapshot.Meds
                snapshot.HideoutCompromise
                (snapshot.Outcome = OperationOutcomeKind.Active)
                rosterEligibility
                plan

    let ToggleSoldierCalibre (actorId: string) (op: OperationState) : OperationState =
        if String.IsNullOrWhiteSpace actorId then
            op
        else
            Operation.toggleSoldierCalibre (ActorId actorId) op

    let private toRaidSiteKind (site: RaidSiteId) : RaidSiteKind =
        match site with
        | Farmstead -> RaidSiteKind.Farmstead
        | RoadsideRelay -> RaidSiteKind.RoadsideRelay

    let private toRaidSiteId (site: RaidSiteKind) : RaidSiteId =
        match site with
        | RaidSiteKind.RoadsideRelay -> RoadsideRelay
        | _ -> Farmstead

    let TargetSiteKind (op: OperationState) : RaidSiteKind =
        toRaidSiteKind op.TargetSite

    let SelectTargetSite (op: OperationState, site: RaidSiteKind) : OperationState =
        Operation.selectTargetSite (toRaidSiteId site) op

    let CycleTargetSite (op: OperationState) : OperationState =
        let nextSite =
            match op.TargetSite with
            | Farmstead -> RoadsideRelay
            | RoadsideRelay -> Farmstead
        Operation.selectTargetSite nextSite op

    let ToOperationSnapshot (op: OperationState) : OperationSnapshotDto =
        let outcome =
            match op.Outcome with
            | OperationOutcome.OperationActive -> OperationOutcomeKind.Active
            | OperationOutcome.OperationVictory -> OperationOutcomeKind.Victory
            | OperationOutcome.OperationDefeat -> OperationOutcomeKind.Defeat

        let targetSiteName =
            match op.TargetSite with
            | Farmstead -> "Farmstead"
            | RoadsideRelay -> "Roadside Relay"

        let targetSiteKind = toRaidSiteKind op.TargetSite

        let roster =
            Simulation.FarmsteadSoldierSlots
            |> List.choose (fun slot ->
                Map.tryFind slot.Id op.Roster
                |> Option.map (fun s ->
                    { Id = ActorId.value s.Id
                      Hp = s.Hp
                      RevivedCap = s.RevivedCap
                      IsDead = s.IsDead
                      EquippedCalibre = s.EquippedCalibre
                      Food = s.Readiness.Food
                      Hydration = s.Readiness.Hydration
                      Warmth = s.Readiness.Warmth
                      Dryness = s.Readiness.Dryness
                      MedicalRestDays = s.MedicalRestDays }))
            |> List.toArray

        let targetSiteContainers =
            match Map.tryFind op.TargetSite op.Sites with
            | Some siteIntel ->
                siteIntel.Containers
                |> Map.toSeq
                |> Seq.map (snd >> toLootNodeSnapshotDto)
                |> Seq.toArray
            | None -> Array.empty

        OperationSnapshotDto(
            op.Day,
            op.MaxDays,
            op.FirstAidKits,
            op.Weather,
            targetSiteName,
            outcome,
            roster,
            op.Supplies,
            Operation.availableRifles545 op,
            op.ParishAlert,
            op.HideoutCompromise,
            Operation.expectedPatrolCount op,
            Operation.expectedQrfSeconds op,
            op.DroneCharge,
            op.HasRadioWeatherIntel,
            op.HasRadioPatrolIntel,
            Operation.expectedPatrolGoal op,
            Operation.expectedPatrolHp op,
            Operation.relocationCarryLimit op,
            Operation.currentBulkSupplyUnits op,
            op.WasForcedBugOut,
            targetSiteKind,
            targetSiteContainers)
