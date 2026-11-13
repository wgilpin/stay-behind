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

type OrderKind =
    | Hold = 0
    | MoveTo = 1
    | AttackTarget = 2
    | ReviveAlly = 3
    | CacheBergens = 4
    | PilotDrone = 5
    | Extract = 6

[<Struct>]
type SoldierSnapshotDto =
    { Id: string
      Position: Vec3
      Hp: int
      OrderKind: OrderKind
      MoveTarget: Vec3 }

[<Struct>]
type PatrolMemberSnapshotDto =
    { Id: string
      Position: Vec3
      Hp: int
      IsSpotted: bool }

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

type SensorSnapshotDto(navSteers: NavSteerEntryDto[], sightlines: SightlineEntryDto[]) =
    new(navSteers: NavSteerEntryDto[]) = SensorSnapshotDto(navSteers, Array.empty)

    member _.NavSteers =
        if isNull (box navSteers) then Array.empty else navSteers

    member _.Sightlines =
        if isNull (box sightlines) then Array.empty else sightlines

type PlayerCommandKind =
    | MoveSoldier = 0

[<Struct>]
type PlayerCommandDto =
    { Kind: PlayerCommandKind
      ActorId: string
      Destination: Vec3 }

type SimEventKind =
    | SoldierArrived = 0

[<Struct>]
type SimEventDto =
    { Kind: SimEventKind
      ActorId: string
      Position: Vec3 }

type SimulationSnapshotDto(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[], patrol: PatrolMemberSnapshotDto[]) =
    new(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[]) =
        SimulationSnapshotDto(elapsedSeconds, soldiers, Array.empty)

    member _.ElapsedSeconds = elapsedSeconds
    member _.Soldiers = soldiers

    member _.Patrol =
        if isNull (box patrol) then Array.empty else patrol

type StepResultDto(state: SimulationState, snapshot: SimulationSnapshotDto, events: SimEventDto[]) =
    member _.State = state
    member _.Snapshot = snapshot
    member _.Events = events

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
              Bounds = MapBounds.create -26.0f 26.0f -26.0f 26.0f }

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

    let ToSnapshot (state: SimulationState) : SimulationSnapshotDto =
        let soldiers =
            state.Soldiers
            |> Map.toSeq
            |> Seq.map (fun (_, soldier) ->
                let orderKind, moveTarget =
                    match soldier.ActiveOrder with
                    | Hold -> OrderKind.Hold, Vec3.zero
                    | MoveTo dest -> OrderKind.MoveTo, dest
                    | AttackTarget _ -> OrderKind.AttackTarget, Vec3.zero
                    | ReviveAlly _ -> OrderKind.ReviveAlly, Vec3.zero
                    | CacheBergens -> OrderKind.CacheBergens, Vec3.zero
                    | PilotDrone dest -> OrderKind.PilotDrone, dest
                    | Extract -> OrderKind.Extract, Vec3.zero

                { Id = ActorId.value soldier.Id
                  Position = soldier.Position
                  Hp = soldier.Hp
                  OrderKind = orderKind
                  MoveTarget = moveTarget })
            |> Seq.toArray

        let patrol =
            state.Patrol
            |> Map.toSeq
            |> Seq.map (fun (_, memberState) ->
                { Id = ActorId.value memberState.Id
                  Position = memberState.Position
                  Hp = memberState.Hp
                  IsSpotted = memberState.IsSpotted })
            |> Seq.toArray

        SimulationSnapshotDto(state.ElapsedSeconds, soldiers, patrol)

    let private toCommandList (commands: IReadOnlyList<PlayerCommandDto>) : PlayerCommand list =
        if isNull commands then
            []
        else
            [ for i in 0 .. commands.Count - 1 do
                  let c = commands.[i]
                  match c.Kind with
                  | PlayerCommandKind.MoveSoldier ->
                      yield MoveSoldier(ActorId c.ActorId, c.Destination)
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
                      Sightlines = Map.empty } }

        ToSnapshot nextState

    let CreateScenario (config: ScenarioConfigDto) : SimulationState =
        let spawns : SoldierSpawnConfig list =
            if isNull (box config.Spawns) then
                []
            else
                config.Spawns
                |> Array.map (fun s -> { SoldierSpawnConfig.Id = ActorId s.Id; SpawnPosition = s.Position })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = Simulation.DefaultMaxSightRange
              Spawns = spawns
              PatrolSpawns = [] }

    let CreatePatrolScenario (config: PatrolScenarioConfigDto) : SimulationState =
        let soldierSpawns : SoldierSpawnConfig list =
            if isNull (box config.Soldiers) then
                []
            else
                config.Soldiers
                |> Array.map (fun s -> { SoldierSpawnConfig.Id = ActorId s.Id; SpawnPosition = s.Position })
                |> Array.toList

        let patrolSpawns : PatrolSpawnConfig list =
            if isNull (box config.Patrol) then
                []
            else
                config.Patrol
                |> Array.map (fun p -> { PatrolSpawnConfig.Id = ActorId p.Id; SpawnPosition = p.Position })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              Spawns = soldierSpawns
              PatrolSpawns = patrolSpawns }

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

        let nextState, events =
            Simulation.step
                state
                { DeltaSeconds = deltaSeconds
                  Commands = cmdList
                  Sensors =
                    { NavSteer = navMap
                      Sightlines = sightlineMap } }

        let eventDtos =
            events
            |> List.map (fun ev ->
                match ev with
                | SoldierArrived(actorId, pos) ->
                    { Kind = SimEventKind.SoldierArrived
                      ActorId = ActorId.value actorId
                      Position = pos })
            |> List.toArray

        StepResultDto(nextState, ToSnapshot nextState, eventDtos)
