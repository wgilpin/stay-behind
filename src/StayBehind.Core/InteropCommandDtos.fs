namespace StayBehind.Core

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
