namespace StayBehind.Core

open System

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
    | Pe8Armed = 26
    | ThermiteStarted = 27
    | FixtureDestroyed = 28
    | RadioCallStarted = 29
    | HeadworksGateBlocked = 30
    | DormantChargeStaged = 31

type TacticalFixtureStateKind =
    | Locked = 0
    | Open = 1
    | Intact = 2
    | DelayArmed = 3
    | BurningThermite = 4
    | DestroyedSilent = 5
    | DestroyedBlast = 6
    | DormantPe8 = 7
    | DormantThermite = 8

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
    member this.IsDestroyed =
        this.State = TacticalFixtureStateKind.DestroyedSilent
        || this.State = TacticalFixtureStateKind.DestroyedBlast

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
