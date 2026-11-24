namespace StayBehind.Core

type WeatherCondition =
    | Clear = 0
    | Rain = 1
    | Fog = 2
    | Snow = 3

type SupplyKind =
    | Rations = 0
    | Fuel = 1
    | Meds = 2
    | Batteries = 3
    | Ammo556 = 4
    | Ammo545 = 5
    | Rifle545 = 6
    | DemoParts = 7
    | RelayCodes = 8
    | Grenades = 9
    | Ammo22Lr = 10
    | Ammo9mm = 11
    | SmokeGrenades = 12
    | ThermiteCharges = 13
    | DelayPe8Charges = 14
    | ClaymoreMines = 15

type SupplyWeightClass =
    | Light = 0
    | Heavy = 1

type RifleCalibre =
    | Nato556 = 0
    | Ru545 = 1

[<Struct>]
type SupplyStock =
    { Rations: int
      Fuel: int
      Meds: int
      DroneBatteries: int
      Ammo556: int
      Ammo545: int
      Rifles545: int
      DemolitionParts: int
      RelayCodes: int }

[<Struct>]
type SupplyBundle =
    { Kind: SupplyKind
      Quantity: int }

type LootNodeKind =
    | Container = 0
    | Corpse = 1
    | CommsRelay = 2

type LootNode =
    { Id: NodeId
      Kind: LootNodeKind
      Position: Vec3
      Label: string
      Contents: SupplyBundle list
      SearchDurationSeconds: float32
      IsCorpseDiscovered: bool
      CheckInRemainingSeconds: float32 option }

type SoldierInteraction =
    | Searching of nodeId: NodeId * remainingSeconds: float32 * totalSeconds: float32
    | RiggingRelay of nodeId: NodeId * remainingSeconds: float32 * totalSeconds: float32
    | Breaching of nodeId: NodeId * remainingSeconds: float32 * totalSeconds: float32

type TacticalFixtureKind =
    | WireFenceBreach = 0
    | LockedDoorBreach = 1
    | ExteriorPe8Target = 2
    | InteriorThermiteTarget = 3

type TacticalFixtureState =
    | Locked
    | Open
    | Intact
    | DormantPe8
    | DormantThermite
    | DelayArmed of remainingSeconds: float32
    | BurningThermite of remainingSeconds: float32
    | DestroyedSilent
    | DestroyedBlast

type TacticalFixture =
    { Id: NodeId
      Kind: TacticalFixtureKind
      Position: Vec3
      Label: string
      State: TacticalFixtureState }

type ActiveOrder =
    | Hold
    | MoveTo of destination: Vec3
    | AttackTarget of targetId: ActorId
    | ReviveAlly of allyId: ActorId
    | CacheBergens
    | PilotDrone of destination: Vec3
    | Extract
    | Interact of nodeId: NodeId
    | RetreatMapEdge

type CoverGrade =
    | None = 0
    | Partial = 1
    | High = 2

[<Struct>]
type CoverSlot =
    { Grade: CoverGrade
      Normal: Vec3 }

type SoldierStance =
    | Standing = 0
    | Kneeling = 1
    | Prone = 2

type SquadRoe =
    | WeaponsHold = 0
    | WeaponsTight = 1
    | WeaponsFree = 2

[<Struct>]
type ReadinessState =
    { Food: float32
      Hydration: float32
      Warmth: float32
      Dryness: float32 }

type SoldierState =
    { Id: ActorId
      Position: Vec3
      Hp: int
      RevivedCap: int
      CarryingBergen: bool
      PocketItem: SupplyBundle option
      CarriedBergenLoot: SupplyBundle list
      ActiveInteraction: SoldierInteraction option
      EquippedCalibre: RifleCalibre
      AmmoRounds: int
      Readiness: ReadinessState
      Stamina: float32
      IsSprinting: bool
      Stance: SoldierStance
      ActiveOrder: ActiveOrder
      Cover: CoverSlot option
      WeaponCooldown: float32
      Suppression: float32
      Grenades: int
      Loadout: SoldierLoadout
      ActiveWeaponSlot: ActiveWeaponSlot
      Ammo22LrRounds: int
      Ammo9mmRounds: int }

type PatrolGoalKind =
    | WaypointPatrol = 0
    | Bivouac = 1
    | VillageSweep = 2

type PatrolFallbackState =
    | NotTriggered = 0
    | FallingBack = 1
    | Regrouped = 2

type PatrolPosture =
    | Patrolling
    | Investigating
    | Engaging
    | Routing
    | FallingBack
    | RunningOffMap
    | EscapedOffMap

type PatrolAlarmPhase =
    | NoAlarm
    | ApproachingCorpse of corpseId: NodeId * corpsePos: Vec3
    | InspectingCorpse of corpseId: NodeId * corpsePos: Vec3 * remainingSeconds: float32
    | SeekingRadioCover of anchorThreatPos: Vec3 * coverTarget: Vec3 option * remainingSeconds: float32
    | TransmittingRadio of callOrigin: Vec3 * remainingSeconds: float32

type AcousticTier =
    | LoudUnsuppressed = 0
    | SuppressedSupersonic = 1
    | SubsonicSilent = 2
    | MeleeSilent = 3

type PatrolMemberState =
    { Id: ActorId
      Position: Vec3
      Hp: int
      IsSpotted: bool
      Cover: CoverSlot option
      Posture: PatrolPosture
      Waypoints: Vec3 list
      CurrentWaypointIndex: int
      WeaponCooldown: float32
      Facing: Vec3
      Stance: SoldierStance
      RestStance: SoldierStance
      IsCampfireWarmer: bool
      DwellRemainingSeconds: float32
      MoveTarget: Vec3 option
      Awareness: float32
      ShockRemainingSeconds: float32
      ShockFlinchRemainingSeconds: float32
      KnownThreatPosition: Vec3 option
      FallbackTarget: Vec3 option
      IsQrfMember: bool
      Suppression: float32
      IsArmoured: bool
      PostAnchor: Vec3
      InvestigateTarget: (Vec3 * float32) option
      AlarmPhase: PatrolAlarmPhase }

[<Struct>]
type SightlineSample =
    { HasLineOfSight: bool
      TargetCover: CoverGrade
      Distance: float32 }

type DroneFlightMode =
    | Grounded = 0
    | Piloted = 1
    | HoverLocked = 2

type DroneState =
    { OperatorId: ActorId
      Position: Vec3
      TargetPosition: Vec3
      Battery: float32
      FlightMode: DroneFlightMode }

type BergenCacheState =
    | Uncached
    | CachedAt of position: Vec3

type QrfWaveState =
    | Dormant
    | Countdown of remainingSeconds: float32
    | WaveActive of waveIndex: int * nextWaveSeconds: float32

type MissionOutcome =
    | InProgress
    | Victory of extracted: ActorId list * lost: ActorId list
    | Defeat
    | RetreatedMapEdge of retreated: ActorId list * lost: ActorId list
    | ScatteredByQrf of scattered: ActorId list * lost: ActorId list

type RaidSiteId =
    | Farmstead
    | RoadsideRelay
    | CustomSite of siteId: string

type RaidSiteKind =
    | Farmstead = 0
    | RoadsideRelay = 1

[<Struct>]
type BaseEntranceZone =
    { Center: Vec3
      Radius: float32
      IsWoodland: bool }

[<Struct>]
type BaseExposureSummary =
    { AnySquadmateInEnemyLos: bool
      NearestEnemyDistance: float32
      CompromiseDelta: int }
    static member Empty : BaseExposureSummary =
        { AnySquadmateInEnemyLos = false
          NearestEnemyDistance = 999.0f
          CompromiseDelta = 0 }

type ActiveGrenade =
    { Id: int
      ThrowerId: ActorId
      Origin: Vec3
      Target: Vec3
      RemainingSeconds: float32
      TotalSeconds: float32 }

type ActiveSmokeCloud =
    { Id: int
      ThrowerId: ActorId
      Center: Vec3
      Radius: float32
      FuseRemainingSeconds: float32
      RemainingSeconds: float32
      TotalSeconds: float32 }

type ClaymoreTriggerMode =
    | Tripwire = 0
    | Command = 1

type EmplacedClaymore =
    { Id: int
      OwnerId: ActorId
      Position: Vec3
      Facing: Vec3
      Mode: ClaymoreTriggerMode
      ArmingRemainingSeconds: float32 }

type SimulationState =
    { ElapsedSeconds: float32
      BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      SoldierWeaponCooldownSeconds: float32
      WeaponDamage: int
      PatrolWeaponDamage: int
      Rng: DeterministicRng
      Weather: WeatherCondition
      Roe: SquadRoe
      Soldiers: Map<ActorId, SoldierState>
      Patrol: Map<ActorId, PatrolMemberState>
      InitialPatrolCount: int
      PatrolRetreatExit: Vec3
      IsPatrolRouted: bool
      AllowOpenExtraction: bool
      EnablePatrolRunners: bool
      EnableQrfTimer: bool
      QrfTriggerDurationSeconds: float32
      QrfRemainingSeconds: float32 option
      QrfWaveState: QrfWaveState
      QrfWaveCount: int
      QrfDispatchOrigin: Vec3 option
      SiteRadioConfirmRemainingSeconds: float32 option
      AmbushAlertElapsedSeconds: float32 option
      ParishAlert: int
      EscapedRunnerIds: ActorId list
      PatrolFallbackState: PatrolFallbackState
      FallbackElapsedSeconds: float32
      PatrolGoal: PatrolGoalKind
      CampfirePosition: Vec3 option
      WaypointDwellSeconds: float32
      Drone: DroneState option
      BergenCache: BergenCacheState
      CachedBergenLoot: SupplyBundle list
      LootNodes: Map<NodeId, LootNode>
      TacticalFixtures: Map<NodeId, TacticalFixture>
      FirstAidKits: int
      TrackAmmo: bool
      AllocatedAmmo556: int
      AllocatedAmmo545: int
      AllocatedMeds: int
      AllocatedDroneBatteries: int
      LootedMedsIntoKits: int
      CarriedInPocketSupplies: SupplyStock
      StartingCalibres: Map<ActorId, RifleCalibre>
      RaidSite: RaidSiteId
      SiteId: string
      MapBounds: MapBounds
      BaseEntrance: BaseEntranceZone option
      BaseExposure: BaseExposureSummary option
      QrfEntryAnchors: Vec3 list
      GarrisonQrfAnchor: Vec3 option
      RetreatExits: Vec3 list
      StagedDemolitionParts: int
      StagedRelayCodes: int
      IsRelayRigged: bool
      ActiveGrenades: ActiveGrenade list
      NextGrenadeId: int
      ActiveSmokeClouds: ActiveSmokeCloud list
      NextSmokeCloudId: int
      EmplacedClaymores: EmplacedClaymore list
      NextClaymoreId: int
      AllocatedGrenades: int
      AllocatedAmmo22Lr: int
      AllocatedAmmo9mm: int
      StartingSoldierHp: Map<ActorId, int>
      StartingDroneBattery: float32
      StartingFixtureStates: Map<NodeId, TacticalFixtureState>
      HasSortieActivity: bool
      IsSortieScrubbed: bool
      DiscoveredOccupationIds: Set<string>
      AbandonedFieldCache: (Vec3 * SupplyBundle list) option
      RemainingGarrisonReserve: int
      IsRelaySabotaged: bool
      IsFuelSabotaged: bool
      IsGarrisonHqSabotaged: bool
      ParishModifiers: ParishRuntimeModifiers
      NightMinutes: float32
      Outcome: MissionOutcome }

type SortieExtractionTier =
    | SortieScrubbed = 0
    | WithdrawnToHideout = 1
    | MissionComplete = 2

type PlayerCommand =
    | MoveSoldier of actorId: ActorId * destination: Vec3
    | OrderAttackTarget of actorId: ActorId * targetId: ActorId
    | OrderCacheBergens of actorId: ActorId
    | OrderRetrieveBergens of actorId: ActorId
    | OrderInteract of actorId: ActorId * nodeId: NodeId
    | OrderReviveAlly of actorId: ActorId * allyId: ActorId
    | SetSprint of actorId: ActorId * isSprinting: bool
    | SetStance of actorId: ActorId * stance: SoldierStance
    | OrderPilotDrone of actorId: ActorId * destination: Vec3
    | OrderGroundDrone of actorId: ActorId option
    | SetWeather of weather: WeatherCondition
    | SetSquadRoe of roe: SquadRoe
    | OrderExtract of actorId: ActorId
    | OrderExtractSquad
    | OrderRetreatMapEdge of actorId: ActorId
    | OrderRetreatSquad
    | ThrowGrenade of actorId: ActorId * targetPos: Vec3
    | UseKitItem of actorId: ActorId * itemKey: string
    | UseKitItemAt of actorId: ActorId * itemKey: string * target: Vec3
    /// Positioned kit use with an explicit XZ facing (Claymore two-click aim); zero facing falls back to away-from-soldier.
    | UseKitItemAimed of actorId: ActorId * itemKey: string * target: Vec3 * facing: Vec3

type SensorSnapshot =
    { NavSteer: Map<ActorId, Vec3>
      Sightlines: Map<ActorId * ActorId, SightlineSample>
      AdjacentCover: Map<ActorId, CoverSlot>
      NearbyCover: Map<ActorId, Vec3 * CoverSlot> }

type StepInput =
    { DeltaSeconds: float32
      Commands: PlayerCommand list
      Sensors: SensorSnapshot }

type SimEvent =
    | SoldierArrived of actorId: ActorId * position: Vec3
    | ShotFired of shooterId: ActorId * targetId: ActorId * shooterPos: Vec3 * targetPos: Vec3 * hit: bool
    | ActorDamaged of targetId: ActorId * attackerId: ActorId * damage: int * remainingHp: int * position: Vec3
    | ActorDowned of actorId: ActorId * position: Vec3
    | PatrolRouted
    | SquadDefeated
    | BergensCached of actorId: ActorId * position: Vec3
    | BergensRetrieved of actorId: ActorId * position: Vec3
    | LootCollected of actorId: ActorId * nodeId: NodeId * collectedCount: int
    | AllyRevived of rescuerId: ActorId * allyId: ActorId * restoredHp: int
    | SquadExtracted of extracted: ActorId list * lost: ActorId list
    | SquadRetreatedMapEdge of retreated: ActorId list * lost: ActorId list
    | RunnerEscaped of actorId: ActorId * position: Vec3
    | QrfTriggered of durationSeconds: float32
    | QrfWaveSpawned of waveIndex: int * spawnedCount: int * entryPosition: Vec3
    | SquadScatteredByQrf of scattered: ActorId list * lost: ActorId list
    | RelayRigged of actorId: ActorId * nodeId: NodeId
    | GrenadeThrown of grenadeId: int * throwerId: ActorId * origin: Vec3 * target: Vec3
    | GrenadeDetonated of grenadeId: int * throwerId: ActorId * position: Vec3
    | CorpseDiscovered of observerId: ActorId * corpseNodeId: NodeId * position: Vec3
    | CheckInMissed of corpseNodeId: NodeId * postAnchor: Vec3
    | BreachOpened of actorId: ActorId * nodeId: NodeId * position: Vec3
    | SmokeThrown of cloudId: int * throwerId: ActorId * origin: Vec3 * target: Vec3
    | SmokeDissipated of cloudId: int * position: Vec3
    | ClaymoreEmplaced of mineId: int * ownerId: ActorId * position: Vec3 * facing: Vec3 * mode: ClaymoreTriggerMode
    | ClaymoreDetonated of mineId: int * ownerId: ActorId * position: Vec3
    | Pe8Armed of actorId: ActorId * fixtureId: NodeId * position: Vec3
    | ThermiteStarted of actorId: ActorId * fixtureId: NodeId * position: Vec3
    | FixtureDestroyed of fixtureId: NodeId * position: Vec3 * isBlast: bool
    | RadioCallStarted of actorId: ActorId * position: Vec3
    | HeadworksGateBlocked of actorId: ActorId * fixtureId: NodeId * position: Vec3
    | DormantChargeStaged of actorId: ActorId * fixtureId: NodeId * position: Vec3 * isThermite: bool

type SoldierSpawnConfig =
    { Id: ActorId
      SpawnPosition: Vec3 }

type PatrolSpawnConfig =
    { Id: ActorId
      SpawnPosition: Vec3
      Waypoints: Vec3 list }

type RaidMapDefinition =
    { SiteId: string
      Bounds: MapBounds
      BaseEntrance: BaseEntranceZone
      SquadSpawns: SoldierSpawnConfig list
      BivouacPatrolSpawns: PatrolSpawnConfig list
      SweepPatrolSpawns: PatrolSpawnConfig list
      ReinforcementSpawns: PatrolSpawnConfig list
      CampfirePosition: Vec3 option
      QrfEntryAnchors: Vec3 list
      GarrisonQrfAnchor: Vec3 option
      RetreatExits: Vec3 list
      LootAnchors: Map<NodeId, Vec3>
      CommsRelayAnchor: Vec3 option
      TacticalFixtures: Map<NodeId, TacticalFixture> }

type ScenarioConfig =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      MaxSightRange: float32
      WeaponRange: float32
      WeaponCooldownSeconds: float32
      WeaponDamage: int
      Seed: uint32
      StartCarryingBergens: bool
      SeedRaidLoot: bool
      FirstAidKits: int
      DroneOperatorId: ActorId option
      Spawns: SoldierSpawnConfig list
      PatrolSpawns: PatrolSpawnConfig list
      PatrolRetreatExit: Vec3
      AllowOpenExtraction: bool
      TrackAmmo: bool
      EnablePatrolRunners: bool
      EnableQrfTimer: bool
      QrfTriggerDurationSeconds: float32 }

type RadioMode =
    | RadioOff = 0
    | RadioListen = 1
    | RadioTransmit = 2

type PersistentSoldier =
    { Id: ActorId
      Hp: int
      RevivedCap: int
      IsDead: bool
      EquippedCalibre: RifleCalibre
      Readiness: ReadinessState
      PocketItem: SupplyBundle option
      MedicalRestDays: int
      Loadout: SoldierLoadout }

type OperationOutcome =
    | OperationActive
    | OperationVictory
    | OperationDefeat

type SiteIntelState =
    { Site: RaidSiteId
      Containers: Map<NodeId, LootNode> }

type HideoutDayPlan =
    { CookHotMeal: bool
      DryKit: bool
      ChargeDrone: bool
      TreatSoldierIds: ActorId list
      RadioMode: RadioMode }
    static member Empty : HideoutDayPlan =
        { CookHotMeal = false
          DryKit = false
          ChargeDrone = false
          TreatSoldierIds = []
          RadioMode = RadioMode.RadioOff }
