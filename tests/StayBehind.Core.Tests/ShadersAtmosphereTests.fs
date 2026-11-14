module StayBehind.Core.Tests.ShadersAtmosphereTests

open System
open System.IO
open System.Security.Cryptography
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private sha256Hex (path: string) =
    use stream = File.OpenRead(path)
    use sha = SHA256.Create()
    let hash = sha.ComputeHash(stream)
    BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant()

[<Fact>]
let ``StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")

    let expectedDigests =
        Map.ofList
            [ "Ai.fs", "f201bb77e0edc5737347c90505fffd094728e76a7f358b00dbc13045bc74567a"
              "Combat.fs", "dc4cd462693bbb0c5d25e9aa7dca8b20ca2311e1b3ae171fabe8449e8086d9b3"
              "Domain.fs", "5ea679a7f3670623e6094b669bc3fb12d37c84e080f2b0350a63e95e29c082ac"
              "Interop.fs", "e54adaeafe910dbb2c5d9c1e7081349ca12475be34a1dbaa91802da7cf161c65"
              "Primitives.fs", "9f566292cdeeb50d692be932ae12e9407f03fffea176c458e0ac87b00670d940"
              "Readiness.fs", "12cfc71e9202b8cb4f84010afea25c9f51fb08541deb596247044950deec5764"
              "Simulation.fs", "85b35965d11ed99428fb23a9ea35003945dde728d79e4ae8b869b3b47eb22391"
              "Weather.fs", "48d0b9aac7817cf54aaa8e52993021eef7711402d76b85dd58efaef4641a1499"
              "StayBehind.Core.fsproj", "da40b6aadbf91f1f67dd8b17f2a39cb8d095ffde82a04f3f935778d107a4d5d2" ]

    let actualFiles =
        Directory.GetFiles(coreDir)
        |> Array.filter (fun p -> p.EndsWith(".fs", StringComparison.Ordinal) || p.EndsWith(".fsproj", StringComparison.Ordinal))
        |> Array.map Path.GetFileName
        |> Set.ofArray

    let expectedFiles = expectedDigests |> Map.keys |> Set.ofSeq
    Assert.Equal<Set<string>>(expectedFiles, actualFiles)

    for KeyValue(fileName, expectedSha) in expectedDigests do
        let fullPath = Path.Combine(coreDir, fileName)
        Assert.Equal(expectedSha, sha256Hex fullPath)

    let coreAssembly = typeof<SimulationState>.Assembly
    let referencedNames =
        coreAssembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)

    Assert.DoesNotContain(referencedNames, fun name -> not (isNull name) && name.Contains("GodotSharp"))

[<Fact>]
let ``FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let shadersDir = Path.Combine(repoRoot, "src", "StayBehind", "Shaders")
    let shaderPath = Path.Combine(shadersDir, "fog_of_war.gdshader")
    let materialPath = Path.Combine(shadersDir, "mat_fog_of_war.tres")
    let rendererPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "FogOfWarRenderer.cs")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")

    // 1. AC-2: Spatial fog-of-war shader & ShaderMaterial on disk with world-XZ + dimming uniforms
    Assert.True(File.Exists(shaderPath), $"Expected spatial fog shader at {shaderPath}")
    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("shader_type spatial;", shaderText)
    Assert.Contains("blend_mix", shaderText)
    Assert.Contains("unshaded", shaderText)
    Assert.Contains("depth_draw_never", shaderText)
    Assert.Contains("uniform sampler2D fog_texture", shaderText)
    Assert.Contains("uniform vec2 map_min", shaderText)
    Assert.Contains("uniform vec2 map_size", shaderText)
    Assert.Contains("uniform float unexplored_darkness", shaderText)
    Assert.Contains("uniform float explored_darkness", shaderText)
    Assert.Contains("MODEL_MATRIX", shaderText)

    Assert.True(File.Exists(materialPath), $"Expected ShaderMaterial .tres at {materialPath}")
    let materialText = File.ReadAllText(materialPath)
    Assert.Contains("""[gd_resource type="ShaderMaterial" """, materialText)
    Assert.Contains("res://Shaders/fog_of_war.gdshader", materialText)

    // 2. AC-3: FogOfWarRenderer.cs maintains 2D Image/ImageTexture, persistent explored memory,
    // soldier EffectiveSightRange + Drone ReconRadius, Jolt obstacle LOS, MaterialOverlay binding,
    // and preserves patrol IsSpotted visibility & SelectionBody collider toggling.
    Assert.True(File.Exists(rendererPath), $"Expected FogOfWarRenderer.cs at {rendererPath}")
    let rendererText = File.ReadAllText(rendererPath)
    Assert.Contains("ImageTexture", rendererText)
    Assert.Contains("EffectiveSightRange", rendererText)
    Assert.Contains("ReconRadius", rendererText)
    Assert.Contains("DroneFlightMode.Grounded", rendererText)
    Assert.Contains("PhysicsRayQueryParameters3D", rendererText)
    Assert.Contains("TerrainLayer", rendererText)
    Assert.Contains("ObstacleLayer", rendererText)
    Assert.Contains("MaterialOverlay", rendererText)
    Assert.Contains("SetShaderParameter", rendererText)
    Assert.Contains("member.IsSpotted", rendererText)
    Assert.Contains("SelectionBody/CollisionShape3D", rendererText)
    Assert.Contains("GetVisibilityAt", rendererText)
    Assert.Contains("GetExploredAt", rendererText)

    // 3. AC-3: FarmsteadSlice1.tscn wires mat_fog_of_war.tres on FogOfWarRenderer with zero BoxMesh regressions
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("res://Shaders/mat_fog_of_war.tres", tscnText)
    Assert.Contains("""[node name="FogOfWarRenderer" """, tscnText)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)
