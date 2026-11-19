namespace StayBehind.Core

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
      IsArmoured: bool
      IsSeekingRadioCover: bool
      IsRadioCalling: bool }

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
