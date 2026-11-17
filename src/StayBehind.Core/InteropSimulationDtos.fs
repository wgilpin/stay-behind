namespace StayBehind.Core

open System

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
    | Investigating = 6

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
      SearchDurationSeconds: float32
      IsCorpseDiscovered: bool
      CheckInRemainingSeconds: float32 }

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
      IsBreaching: bool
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
      AmmoRounds: int
      Suppression: float32
      IsPinned: bool
      Grenades: int
      PrimaryWeapon: PrimaryWeaponKind
      ActiveWeaponSlot: ActiveWeaponSlot
      HasSuppressed9mm: bool
      HasFsDagger: bool
      EntryTool: EntryToolKind
      Ammo22LrRounds: int
      Ammo9mmRounds: int
      SmokeGrenades: int
      DelayPe8Charges: int
      ThermiteCharges: int
      ClaymoreMines: int }

[<Struct>]
type ActiveGrenadeDto =
    { Id: int
      ThrowerId: string
      Origin: Vec3
      Target: Vec3
      RemainingSeconds: float32
      TotalSeconds: float32 }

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
      KnownThreatPosition: Vec3
      IsQrfMember: bool
      Suppression: float32
      IsPinned: bool
      IsArmoured: bool }

type QrfPhaseKind =
    | Dormant = 0
    | Countdown = 1
    | WaveActive = 2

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
    | ThrowGrenade = 14
    | UseKitItem = 15

[<Struct>]
type PlayerCommandDto =
    { Kind: PlayerCommandKind
      ActorId: string
      Destination: Vec3
      TargetId: string }
    static member UseKitItem(actorId: string, itemKey: string) : PlayerCommandDto =
        { Kind = PlayerCommandKind.UseKitItem
          ActorId = actorId
          Destination = Vec3.zero
          TargetId = if isNull itemKey then "" else itemKey }

    /// Positioned kit use (`smoke`); reuses `PlayerCommandKind.UseKitItem` so the kind count stays 16.
    static member UseKitItemAt(actorId: string, itemKey: string, target: Vec3) : PlayerCommandDto =
        { Kind = PlayerCommandKind.UseKitItem
          ActorId = actorId
          Destination = target
          TargetId = if isNull itemKey then "" else itemKey }

    static member ThrowGrenade(actorId: string, targetPosition: Vec3) : PlayerCommandDto =
        { Kind = PlayerCommandKind.ThrowGrenade
          ActorId = actorId
          Destination = targetPosition
          TargetId = "" }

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
    | QrfWaveSpawned = 16
    | GrenadeThrown = 17
    | GrenadeDetonated = 18
      | CorpseDiscovered = 19
      | CheckInMissed = 20
      | BreachOpened = 21
      | SmokeThrown = 22
      | SmokeDissipated = 23
      | ClaymoreEmplaced = 24
      | ClaymoreDetonated = 25

type TacticalFixtureStateKind =
    | Locked = 0
    | Open = 1
    | Intact = 2
    | DelayArmed = 3
    | BurningThermite = 4
    | DestroyedSilent = 5
    | DestroyedBlast = 6

[<Struct>]
type TacticalFixtureAnchorDto =
    { NodeId: string
      Kind: TacticalFixtureKind
      Position: Vec3
      Label: string }

[<Struct>]
type TacticalFixtureSnapshotDto =
    { Id: string
      Kind: TacticalFixtureKind
      Position: Vec3
      Label: string
      State: TacticalFixtureStateKind
      RequiredTool: EntryToolKind
      IsLocked: bool
      IsOpen: bool
      TimerRemainingSeconds: float32 }

[<Struct>]
type SimEventDto =
    { Kind: SimEventKind
      ActorId: string
      TargetId: string
      Position: Vec3
      TargetPosition: Vec3
      Hit: bool
      Damage: int
      RemainingHp: int
      AcousticTier: AcousticTier }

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
        tacticalFixtures: TacticalFixtureAnchorDto[]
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
            Array.empty)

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
            Array.empty)
