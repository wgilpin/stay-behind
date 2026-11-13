module StayBehind.Core.Tests.InteropSeamTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Core_assembly_has_zero_GodotSharp_references`` () =
    let coreAssembly = typeof<SimulationState>.Assembly
    let referencedNames =
        coreAssembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)

    Assert.DoesNotContain(referencedNames, fun name -> not (isNull name) && name.Contains("GodotSharp"))

[<Fact>]
let ``CreateScenario_seeds_four_holding_soldiers_at_configured_spawns`` () =
    let config : ScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          Spawns =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |] }

    let state = Interop.CreateScenario config
    let snapshot = Interop.ToSnapshot state

    Assert.Equal(4, snapshot.Soldiers.Length)
    for expected in config.Spawns do
        let actual = snapshot.Soldiers |> Array.find (fun s -> s.Id = expected.Id)
        Assert.Equal(expected.Position, actual.Position)
        Assert.Equal(100, actual.Hp)
        Assert.Equal(OrderKind.Hold, actual.OrderKind)

[<Fact>]
let ``PreviewCommands_projects_pending_MoveSoldier_targets_before_sensor_sampling`` () =
    let config = Interop.DefaultConfig()
    let state = Interop.CreateScenario config
    let target = Vec3.create 4.0f 0.0f -4.0f
    let commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = target
             TargetId = "" } |]

    let preview = Interop.PreviewCommands state commands
    let s2 = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    Assert.Equal(0.0f, preview.ElapsedSeconds)
    Assert.Equal(OrderKind.MoveTo, s2.OrderKind)
    Assert.Equal(target, s2.MoveTarget)
    Assert.Equal(config.Spawns.[1].Position, s2.Position)
