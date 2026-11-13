module StayBehind.Core.Tests.RuralEnvironmentTests

open System
open System.Globalization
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

let private extractExtResourcePaths (tscnText: string) =
    let rx = Regex("""\[ext_resource\s+[^\]]*path="([^"]+)"[^\]]*id="([^"]+)"\]""")
    rx.Matches(tscnText)
    |> Seq.cast<Match>
    |> Seq.map (fun m -> m.Groups.[2].Value, m.Groups.[1].Value)
    |> Map.ofSeq

let private resolveResPath (repoRoot: string) (resPath: string) =
    let relative =
        if resPath.StartsWith("res://", StringComparison.Ordinal) then
            resPath.Substring("res://".Length)
        else
            resPath
    Path.Combine(repoRoot, "src", "StayBehind", relative.Replace('/', Path.DirectorySeparatorChar))

let private parseFloatArray (raw: string) =
    raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun s -> Single.Parse(s.Trim(), CultureInfo.InvariantCulture))

[<Fact>]
let ``StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")

    let expectedDigests =
        Map.ofList
            [ "Ai.fs", "f201bb77e0edc5737347c90505fffd094728e76a7f358b00dbc13045bc74567a"
              "Combat.fs", "dc4cd462693bbb0c5d25e9aa7dca8b20ca2311e1b3ae171fabe8449e8086d9b3"
              "Domain.fs", "5ea679a7f3670623e6094b669bc3fb12d37c84e080f2b0350a63e95e29c082ac"
              "Interop.fs", "fd78731e981ce1495977f86db9bab9a42b938207cdc09cbe9af73a9aa8560fd0"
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

    let state = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    let snap = Interop.ToSnapshot state
    Assert.Equal(4, snap.Soldiers.Length)
    Assert.Equal(6, snap.Patrol.Length)
    Assert.Equal(WeatherCondition.Clear, snap.Weather)
    Assert.True(snap.HasDrone)
    for soldier in snap.Soldiers do
        Assert.Equal(0.0f, soldier.Position.Y, 4)

[<Fact>]
let ``FarmsteadSlice1_replaces_flat_ground_box_with_sculpted_sunken_lane_terrain_and_baked_navmesh`` () =
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. Greybox BoxMesh/BoxShape3D ground & bank placeholders must be removed
    Assert.DoesNotContain("""id="Mesh_ground""", tscnText)
    Assert.DoesNotContain("""id="Shape_ground""", tscnText)
    Assert.DoesNotContain("""id="Mesh_bank""", tscnText)
    Assert.DoesNotContain("""id="Shape_bank""", tscnText)

    // 2. Sculpted terrain & earth bank .glb/.tres assets must exist under Assets/Environment/
    let envDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Environment")
    Assert.True(Directory.Exists(envDir), $"Expected environment asset directory at {envDir}")

    let glbFiles = Directory.GetFiles(envDir, "*.glb")
    Assert.True(glbFiles.Length >= 1, "Expected at least one sculpted terrain/bank .glb under Assets/Environment/")
    for glb in glbFiles do
        use fs = File.OpenRead(glb)
        use br = new BinaryReader(fs)
        let magic = br.ReadUInt32()
        Assert.Equal(0x46546C67u, magic) // "glTF" little-endian

    let tresFiles = Directory.GetFiles(envDir, "*.tres")
    Assert.True(tresFiles.Length >= 2, "Expected UK grass/mud StandardMaterial3D and/or HeightMapShape3D .tres files")

    // 3. Ground node on collision_layer = 1 with HeightMapShape3D and sunken-lane vs pasture height differential
    let groundSectionRx = Regex("""\[node name="Ground" type="StaticBody3D" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
    let groundMatch = groundSectionRx.Match(tscnText)
    Assert.True(groundMatch.Success, "Ground StaticBody3D node missing under NavigationRegion3D")
    let groundBlock = groundMatch.Value
    Assert.Contains("collision_layer = 1", groundBlock)
    Assert.Contains("collision_mask = 0", groundBlock)

    let extPaths = extractExtResourcePaths tscnText

    // Locate HeightMapShape3D data either in an external .tres referenced by Ground/CollisionShape3D or inline sub_resource
    let csSectionRx = Regex("""\[node name="CollisionShape3D" type="CollisionShape3D" parent="NavigationRegion3D/Ground"\]([\s\S]*?)(?=\n\[node )""")
    let csMatch = csSectionRx.Match(tscnText)
    Assert.True(csMatch.Success, "Ground/CollisionShape3D node missing")
    let csBlock = csMatch.Value

    let hmContent =
        let extShapeMatch = Regex("""shape = ExtResource\("([^"]+)"\)""").Match(csBlock)
        if extShapeMatch.Success then
            let extId = extShapeMatch.Groups.[1].Value
            let resPath = extPaths |> Map.find extId
            File.ReadAllText(resolveResPath repoRoot resPath)
        else
            let subShapeMatch = Regex("""shape = SubResource\("([^"]+)"\)""").Match(csBlock)
            Assert.True(subShapeMatch.Success, "Ground/CollisionShape3D must reference a HeightMapShape3D resource")
            let subId = subShapeMatch.Groups.[1].Value
            let subRx = Regex($"""\[sub_resource type="HeightMapShape3D" id="{Regex.Escape(subId)}"\]([\s\S]*?)(?=\n\[)""")
            let m = subRx.Match(tscnText)
            Assert.True(m.Success, "Ground/CollisionShape3D must use HeightMapShape3D")
            m.Value

    let widthMatch = Regex("""map_width = (\d+)""").Match(hmContent)
    let depthMatch = Regex("""map_depth = (\d+)""").Match(hmContent)
    let dataMatch = Regex("""map_data = PackedFloat32Array\(([^)]+)\)""").Match(hmContent)
    Assert.True(widthMatch.Success && depthMatch.Success && dataMatch.Success, "HeightMapShape3D must specify map_width, map_depth, and map_data")

    let mapWidth = Int32.Parse(widthMatch.Groups.[1].Value, CultureInfo.InvariantCulture)
    let mapDepth = Int32.Parse(depthMatch.Groups.[1].Value, CultureInfo.InvariantCulture)
    let mapData = parseFloatArray dataMatch.Groups.[1].Value
    Assert.Equal(mapWidth * mapDepth, mapData.Length)

    // Determine Ground transform Y offset and CollisionShape3D XZ scale (defaults: origin Y=0, scale=(1,1,1))
    let groundYOffset =
        let tm = Regex("""transform = Transform3D\([^)]+,\s*[^)]+,\s*([^,)]+),\s*[^)]+\)""").Match(groundBlock)
        if tm.Success then Single.Parse(tm.Groups.[1].Value.Trim(), CultureInfo.InvariantCulture) else 0.0f

    let shapeScaleX, shapeScaleZ =
        let tm = Regex("""transform = Transform3D\(([^,]+),\s*[^,]+,\s*[^,]+,\s*[^,]+,\s*[^,]+,\s*[^,]+,\s*[^,]+,\s*[^,]+,\s*([^,]+),""").Match(csBlock)
        if tm.Success then
            Single.Parse(tm.Groups.[1].Value.Trim(), CultureInfo.InvariantCulture),
            Single.Parse(tm.Groups.[2].Value.Trim(), CultureInfo.InvariantCulture)
        else
            1.0f, 1.0f

    let sampleHeightAt (worldX: float32) (worldZ: float32) =
        let gx = (worldX / shapeScaleX) + float32 (mapWidth - 1) * 0.5f
        let gz = (worldZ / shapeScaleZ) + float32 (mapDepth - 1) * 0.5f
        let ix = Math.Clamp(int (MathF.Round(gx)), 0, mapWidth - 1)
        let iz = Math.Clamp(int (MathF.Round(gz)), 0, mapDepth - 1)
        groundYOffset + mapData.[iz * mapWidth + ix]

    let laneSamples =
        [ for z in [ 16.0f; 18.0f; 20.0f; 21.5f ] do
          for x in [ -3.5f; 0.0f; 3.5f ] do
              yield sampleHeightAt x z ]

    let pastureSamples =
        [ for z in [ -6.0f; 0.0f; 6.0f ] do
          for x in [ -6.0f; 0.0f; 6.0f ] do
              yield sampleHeightAt x z ]

    let maxLaneHeight = List.max laneSamples
    let minPastureHeight = List.min pastureSamples
    Assert.True(
        maxLaneHeight + 0.45f < minPastureHeight,
        $"Expected sunken lane floor (max={maxLaneHeight}) to be at least 0.45m lower than surrounding pasture (min={minPastureHeight})")

    // 4. SunkenLaneBankWest and SunkenLaneBankEast preserved on Cover (collision_layer = 16)
    for bankName in [ "SunkenLaneBankWest"; "SunkenLaneBankEast" ] do
        let bankRx = Regex($"""\[node name="{bankName}" type="StaticBody3D" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
        let bm = bankRx.Match(tscnText)
        Assert.True(bm.Success, $"{bankName} missing under NavigationRegion3D")
        Assert.Contains("collision_layer = 16", bm.Value)

    // 5. NavigationMesh_farmstead has baked walkable polygons spanning sunken lane and northern farmstead
    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let navBlock = navMatch.Value

    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navBlock)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navBlock)
    Assert.True(vertsMatch.Success && polysMatch.Success, "NavigationMesh_farmstead must have baked vertices and polygons")

    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    Assert.True(coords.Length >= 9 && coords.Length % 3 = 0)
    let ys = [| for i in 1 .. 3 .. coords.Length - 1 -> coords.[i] |]
    let zs = [| for i in 2 .. 3 .. coords.Length - 1 -> coords.[i] |]

    let polyCount = Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(").Count
    Assert.True(polyCount >= 10, $"Expected at least 10 baked navmesh polygons, got {polyCount}")
    Assert.True(zs |> Array.exists (fun z -> z >= 15.0f), "Baked navmesh must cover southern sunken lane (Z >= 15)")
    Assert.True(zs |> Array.exists (fun z -> z <= -15.0f), "Baked navmesh must cover northern farmstead (Z <= -15)")
    Assert.True((Array.max ys) - (Array.min ys) >= 0.4f, "Baked navmesh vertices must reflect sculpted terrain elevation")

[<Fact>]
let ``UK_terrain_and_sunken_lane_bank_glbs_bind_StandardMaterial3D_tres_assets`` () =
    let repoRoot = findRepoRoot ()
    let envDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Environment")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. Verify the three StandardMaterial3D .tres assets exist and are valid StandardMaterial3D resources
    let expectedMaterials =
        [ "mat_uk_pasture_grass.tres"
          "mat_uk_mud_track.tres"
          "mat_uk_earth_bank.tres" ]

    for matFile in expectedMaterials do
        let matPath = Path.Combine(envDir, matFile)
        Assert.True(File.Exists(matPath), $"Missing StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    // 2. Verify FarmsteadSlice1.tscn instances uk_terrain.glb and sunken_lane_bank.glb
    Assert.Contains("""path="res://Assets/Environment/uk_terrain.glb" """, tscnText)
    Assert.Contains("""path="res://Assets/Environment/sunken_lane_bank.glb" """, tscnText)
    Assert.Contains("""[node name="TerrainVisual" parent="NavigationRegion3D/Ground" """, tscnText)
    Assert.Contains("""[node name="BankVisual" parent="NavigationRegion3D/SunkenLaneBankWest" """, tscnText)
    Assert.Contains("""[node name="BankVisual" parent="NavigationRegion3D/SunkenLaneBankEast" """, tscnText)

    // 3. Verify .glb.import files remap embedded glTF materials to the external .tres StandardMaterial3D assets
    let terrainImport = File.ReadAllText(Path.Combine(envDir, "uk_terrain.glb.import"))
    Assert.DoesNotContain("_subresources={}", terrainImport)
    Assert.Contains("\"material_0\": {", terrainImport)
    Assert.Contains("\"use_external/enabled\": true", terrainImport)
    Assert.Contains("\"use_external/path\": \"res://Assets/Environment/mat_uk_pasture_grass.tres\"", terrainImport)
    Assert.Contains("\"material_1\": {", terrainImport)
    Assert.Contains("\"use_external/path\": \"res://Assets/Environment/mat_uk_mud_track.tres\"", terrainImport)

    let bankImport = File.ReadAllText(Path.Combine(envDir, "sunken_lane_bank.glb.import"))
    Assert.DoesNotContain("_subresources={}", bankImport)
    Assert.Contains("\"material_0\": {", bankImport)
    Assert.Contains("\"use_external/enabled\": true", bankImport)
    Assert.Contains("\"use_external/path\": \"res://Assets/Environment/mat_uk_earth_bank.tres\"", bankImport)
