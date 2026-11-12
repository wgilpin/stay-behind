namespace StayBehind.Core

open System
open System.Collections.Generic

[<Struct>]
type SoldierSpawnDto =
    { Id: string
      Position: Vec3 }

[<Struct>]
type ScenarioConfigDto =
    { BaseMoveSpeed: float32
      ArrivalRadius: float32
      Spawns: SoldierSpawnDto[] }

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
type NavSteerEntryDto =
    { ActorId: string
      Steer: Vec3 }

type SensorSnapshotDto(navSteers: NavSteerEntryDto[]) =
    member _.NavSteers =
        if isNull (box navSteers) then Array.empty else navSteers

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

type SimulationSnapshotDto(elapsedSeconds: float32, soldiers: SoldierSnapshotDto[]) =
    member _.ElapsedSeconds = elapsedSeconds
    member _.Soldiers = soldiers

type StepResultDto(state: SimulationState, snapshot: SimulationSnapshotDto, events: SimEventDto[]) =
    member _.State = state
    member _.Snapshot = snapshot
    member _.Events = events

module Interop =
    let DefaultConfig () : ScenarioConfigDto =
        { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
          ArrivalRadius = Simulation.DefaultArrivalRadius
          Spawns =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |] }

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

        SimulationSnapshotDto(state.ElapsedSeconds, soldiers)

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
                  Sensors = { NavSteer = Map.empty } }

        ToSnapshot nextState

    let CreateScenario (config: ScenarioConfigDto) : SimulationState =
        let spawns =
            if isNull (box config.Spawns) then
                []
            else
                config.Spawns
                |> Array.map (fun s -> { Id = ActorId s.Id; SpawnPosition = s.Position })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              Spawns = spawns }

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

        let nextState, events =
            Simulation.step
                state
                { DeltaSeconds = deltaSeconds
                  Commands = cmdList
                  Sensors = { NavSteer = navMap } }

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
