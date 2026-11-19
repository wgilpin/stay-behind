namespace StayBehind.Core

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

[<Struct>]
type CameraRigConfigDto =
    { YawDegrees: float32
      PanSpeed: float32
      ZoomStep: float32
      MinOrthoSize: float32
      MaxOrthoSize: float32
      Bounds: MapBounds }

[<Struct>]
type LootAnchorDto =
    { NodeId: string
      Position: Vec3 }

[<Struct>]
type RaidMapDefinitionDto
    (
        siteId: string,
        bounds: MapBounds,
        baseEntranceZone: BaseEntranceZone,
        squadSpawns: SoldierSpawnDto[],
        bivouacPatrolSpawns: PatrolAiSpawnDto[],
        sweepPatrolSpawns: PatrolAiSpawnDto[],
        reinforcementSpawns: PatrolAiSpawnDto[],
        hasCampfire: bool,
        campfirePosition: Vec3,
        qrfEntryAnchors: Vec3[],
        retreatExits: Vec3[],
        lootAnchors: LootAnchorDto[],
        hasCommsRelay: bool,
        commsRelayAnchor: Vec3,
        tacticalFixtures: TacticalFixtureAnchorDto[],
        hasGarrisonQrfAnchor: bool,
        garrisonQrfAnchor: Vec3
    ) =
    new(
        siteId: string,
        bounds: MapBounds,
        baseEntranceZone: BaseEntranceZone,
        squadSpawns: SoldierSpawnDto[],
        bivouacPatrolSpawns: PatrolAiSpawnDto[],
        sweepPatrolSpawns: PatrolAiSpawnDto[],
        reinforcementSpawns: PatrolAiSpawnDto[],
        hasCampfire: bool,
        campfirePosition: Vec3,
        qrfEntryAnchors: Vec3[],
        retreatExits: Vec3[],
        lootAnchors: LootAnchorDto[],
        hasCommsRelay: bool,
        commsRelayAnchor: Vec3,
        tacticalFixtures: TacticalFixtureAnchorDto[]
    ) =
        RaidMapDefinitionDto(
            siteId,
            bounds,
            baseEntranceZone,
            squadSpawns,
            bivouacPatrolSpawns,
            sweepPatrolSpawns,
            reinforcementSpawns,
            hasCampfire,
            campfirePosition,
            qrfEntryAnchors,
            retreatExits,
            lootAnchors,
            hasCommsRelay,
            commsRelayAnchor,
            tacticalFixtures,
            false,
            Vec3.zero)

    new(
        siteId: string,
        bounds: MapBounds,
        baseEntranceZone: BaseEntranceZone,
        squadSpawns: SoldierSpawnDto[],
        bivouacPatrolSpawns: PatrolAiSpawnDto[],
        sweepPatrolSpawns: PatrolAiSpawnDto[],
        reinforcementSpawns: PatrolAiSpawnDto[],
        hasCampfire: bool,
        campfirePosition: Vec3,
        qrfEntryAnchors: Vec3[],
        retreatExits: Vec3[],
        lootAnchors: LootAnchorDto[],
        hasCommsRelay: bool,
        commsRelayAnchor: Vec3
    ) =
        RaidMapDefinitionDto(
            siteId,
            bounds,
            baseEntranceZone,
            squadSpawns,
            bivouacPatrolSpawns,
            sweepPatrolSpawns,
            reinforcementSpawns,
            hasCampfire,
            campfirePosition,
            qrfEntryAnchors,
            retreatExits,
            lootAnchors,
            hasCommsRelay,
            commsRelayAnchor,
            Array.empty,
            false,
            Vec3.zero)

    member _.SiteId = if isNull siteId then "" else siteId
    member _.Bounds = bounds
    member _.BaseEntranceZone = baseEntranceZone
    member _.SquadSpawns = if isNull (box squadSpawns) then Array.empty else squadSpawns
    member _.BivouacPatrolSpawns = if isNull (box bivouacPatrolSpawns) then Array.empty else bivouacPatrolSpawns
    member _.SweepPatrolSpawns = if isNull (box sweepPatrolSpawns) then Array.empty else sweepPatrolSpawns
    member _.ReinforcementSpawns = if isNull (box reinforcementSpawns) then Array.empty else reinforcementSpawns
    member _.HasCampfire = hasCampfire
    member _.CampfirePosition = campfirePosition
    member _.QrfEntryAnchors = if isNull (box qrfEntryAnchors) then Array.empty else qrfEntryAnchors
    member _.RetreatExits = if isNull (box retreatExits) then Array.empty else retreatExits
    member _.LootAnchors = if isNull (box lootAnchors) then Array.empty else lootAnchors
    member _.HasCommsRelay = hasCommsRelay
    member _.CommsRelayAnchor = commsRelayAnchor
    member _.TacticalFixtures = if isNull (box tacticalFixtures) then Array.empty else tacticalFixtures
    member _.HasGarrisonQrfAnchor = hasGarrisonQrfAnchor
    member _.GarrisonQrfAnchor = garrisonQrfAnchor

    static member Empty : RaidMapDefinitionDto =
        RaidMapDefinitionDto(
            "",
            MapBounds.create -30.0f 30.0f -30.0f 30.0f,
            { Center = Vec3.zero; Radius = 3.0f; IsWoodland = false },
            Array.empty,
            Array.empty,
            Array.empty,
            Array.empty,
            false,
            Vec3.zero,
            Array.empty,
            Array.empty,
            Array.empty,
            false,
            Vec3.zero,
            Array.empty,
            false,
            Vec3.zero)
