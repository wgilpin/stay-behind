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

[<Fact>]
let ``FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap`` () =
    let repoRoot = findRepoRoot ()
    let envDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Environment")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. AC-1: Valid binary glTF 2.0 hedgerow & dry-stone wall kits, provenance, StandardMaterial3D .tres, .glb.import, and MeshLibrary
    let kitSpecs =
        [ "uk_hedgerow_segment.glb", "mat_uk_hawthorn_hedge.tres"
          "uk_stone_wall_segment.glb", "mat_uk_dry_stone.tres" ]

    for glbName, matName in kitSpecs do
        let glbPath = Path.Combine(envDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing kit .glb asset: {glbPath}")
        use fs = File.OpenRead(glbPath)
        use br = new BinaryReader(fs)
        Assert.Equal(0x46546C67u, br.ReadUInt32())

        let matPath = Path.Combine(envDir, matName)
        Assert.True(File.Exists(matPath), $"Missing StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        Assert.Contains($"\"use_external/path\": \"res://Assets/Environment/{matName}\"", importText)

    let provenancePath = Path.Combine(envDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected environment kit provenance note at {provenancePath}")

    let meshLibPath = Path.Combine(envDir, "RuralCoverMeshLibrary.tres")
    Assert.True(File.Exists(meshLibPath), $"Missing MeshLibrary asset: {meshLibPath}")
    let meshLibText = File.ReadAllText(meshLibPath)
    Assert.Contains("""[gd_resource type="MeshLibrary" """, meshLibText)
    Assert.Contains("item/0/name =", meshLibText)
    Assert.Contains("item/1/name =", meshLibText)
    Assert.Contains("item/0/mesh =", meshLibText)
    Assert.Contains("item/1/mesh =", meshLibText)
    Assert.Contains("item/0/shapes = [", meshLibText)
    Assert.Contains("item/1/shapes = [", meshLibText)
    Assert.Contains("mat_uk_hawthorn_hedge.tres", meshLibText)
    Assert.Contains("mat_uk_dry_stone.tres", meshLibText)

    // 2. AC-2: All six greybox hedgerow and stone-wall BoxMesh/BoxShape3D sub-resources & StaticBody3D nodes removed
    for subId in
        [ "Mesh_hedgerow_n"; "Shape_hedgerow_n"
          "Mesh_hedgerow_e"; "Shape_hedgerow_e"
          "Mesh_hedgerow_w"; "Shape_hedgerow_w"
          "Mesh_wall_w"; "Shape_wall_w"
          "Mesh_wall_s"; "Shape_wall_s"
          "Mesh_wall_yard_e"; "Shape_wall_yard_e" ] do
        Assert.DoesNotContain($"""id="{subId}" """, tscnText)
        Assert.DoesNotContain($"""id="{subId}""" + "\"", tscnText)

    for nodeName in
        [ "HedgerowNorth"; "HedgerowEast"; "HedgerowWest"
          "StoneWallWest"; "StoneWallSouth"; "StoneWallYardEast" ] do
        Assert.DoesNotContain($"""[node name="{nodeName}" """, tscnText)

    // 3. AC-2: GridMap under NavigationRegion3D wired to RuralCoverMeshLibrary.tres on Cover layer 16 with bake_navigation = false
    let extPaths = extractExtResourcePaths tscnText
    let meshLibExtId =
        extPaths
        |> Map.tryPick (fun id path ->
            if path = "res://Assets/Environment/RuralCoverMeshLibrary.tres" then Some id else None)
    Assert.True(meshLibExtId.IsSome, "FarmsteadSlice1.tscn must reference RuralCoverMeshLibrary.tres as an ext_resource")

    let gridMapRx = Regex("""\[node name="[^"]+" type="GridMap" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
    let gmMatch = gridMapRx.Match(tscnText)
    Assert.True(gmMatch.Success, "Expected a GridMap node directly under NavigationRegion3D")
    let gmBlock = gmMatch.Value
    Assert.Contains($"mesh_library = ExtResource(\"{meshLibExtId.Value}\")", gmBlock)
    Assert.Contains("collision_layer = 16", gmBlock)
    Assert.Contains("collision_mask = 0", gmBlock)
    Assert.Contains("bake_navigation = false", gmBlock)
    Assert.Contains("PackedInt32Array(", gmBlock)

    // 4. Re-baked NavigationMesh_farmstead has walkable coverage and zero floating polygons on top of hedgerows/walls
    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let navBlock = navMatch.Value
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navBlock)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navBlock)
    Assert.True(vertsMatch.Success && polysMatch.Success, "NavigationMesh_farmstead must have baked vertices and polygons")

    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    Assert.True(coords.Length >= 9 && coords.Length % 3 = 0)
    let polyCount = Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(").Count
    Assert.True(polyCount >= 10, $"Expected at least 10 baked navmesh polygons, got {polyCount}")

    // Check no navmesh vertex sits on top of a hedgerow or stone wall in the field/yard zone (outside FarmShed/BarnOutbuilding)
    for i in 0 .. 3 .. coords.Length - 3 do
        let vx, vy, vz = coords.[i], coords.[i + 1], coords.[i + 2]
        let inCoverZone = vx >= -18.0f && vx <= 17.0f && vz >= -17.0f && vz <= 5.0f
        let inShed = vx >= -6.5f && vx <= 0.5f && vz >= -12.75f && vz <= -7.25f
        let inBarn = vx >= 4.5f && vx <= 12.5f && vz >= -18.5f && vz <= -12.5f
        if inCoverZone && not inShed && not inBarn then
            Assert.True(vy < 1.3f, $"Unexpected high navmesh vertex at ({vx}, {vy}, {vz}) — likely baked on top of GridMap cover")

[<Fact>]
let ``FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway`` () =
    let repoRoot = findRepoRoot ()
    let envDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Environment")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. AC-1: Valid binary glTF 2.0 UK farm shed & cutaway outbuilding shell/roof .glb assets + StandardMaterial3D .tres + .glb.import
    let expectedGlbs =
        [ "uk_farm_shed.glb", [ "mat_uk_farm_stone.tres"; "mat_uk_slate_roof.tres"; "mat_uk_weathered_timber.tres" ]
          "uk_cutaway_outbuilding_shell.glb", [ "mat_uk_farm_stone.tres"; "mat_uk_weathered_timber.tres" ]
          "uk_cutaway_outbuilding_roof.glb", [ "mat_uk_slate_roof.tres"; "mat_uk_weathered_timber.tres" ] ]

    for matName in [ "mat_uk_farm_stone.tres"; "mat_uk_slate_roof.tres"; "mat_uk_weathered_timber.tres" ] do
        let matPath = Path.Combine(envDir, matName)
        Assert.True(File.Exists(matPath), $"Missing StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    for glbName, expectedMats in expectedGlbs do
        let glbPath = Path.Combine(envDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing building .glb asset: {glbPath}")
        use fs = File.OpenRead(glbPath)
        use br = new BinaryReader(fs)
        Assert.Equal(0x46546C67u, br.ReadUInt32())

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        for matName in expectedMats do
            Assert.Contains($"\"use_external/path\": \"res://Assets/Environment/{matName}\"", importText)

    let provenanceText = File.ReadAllText(Path.Combine(envDir, "PROVENANCE.md"))
    Assert.Contains("uk_farm_shed.glb", provenanceText)
    Assert.Contains("uk_cutaway_outbuilding_shell.glb", provenanceText)
    Assert.Contains("uk_cutaway_outbuilding_roof.glb", provenanceText)

    // 2. AC-1: Greybox Mesh_shed and Mesh_barn BoxMesh/BoxShape3D/StandardMaterial3D sub-resources removed
    for subId in [ "Mesh_shed"; "Shape_shed"; "Mat_shed"; "Mesh_barn"; "Shape_barn"; "Mat_barn" ] do
        Assert.DoesNotContain($"""id="{subId}" """, tscnText)
        Assert.DoesNotContain($"""id="{subId}""" + "\"", tscnText)

    // 3. AC-1 & AC-2: FarmShed and cutaway BarnOutbuilding wired in FarmsteadSlice1.tscn
    Assert.Contains("""path="res://Assets/Environment/uk_farm_shed.glb" """, tscnText)
    Assert.Contains("""path="res://Assets/Environment/uk_cutaway_outbuilding_shell.glb" """, tscnText)
    Assert.Contains("""path="res://Assets/Environment/uk_cutaway_outbuilding_roof.glb" """, tscnText)

    let extPaths = extractExtResourcePaths tscnText
    let cutawayScriptId =
        extPaths
        |> Map.tryPick (fun id path ->
            if path = "res://Scripts/Presentation/RoofCutawayController.cs" then Some id else None)
    Assert.True(cutawayScriptId.IsSome, "FarmsteadSlice1.tscn must reference RoofCutawayController.cs")

    let controllerPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "RoofCutawayController.cs")
    Assert.True(File.Exists(controllerPath), $"Missing RoofCutawayController.cs at {controllerPath}")

    let shedRx = Regex("""\[node name="FarmShed" type="StaticBody3D" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
    let shedMatch = shedRx.Match(tscnText)
    Assert.True(shedMatch.Success, "FarmShed StaticBody3D missing under NavigationRegion3D")
    Assert.Contains("collision_layer = 4", shedMatch.Value)
    Assert.Contains("collision_mask = 0", shedMatch.Value)
    Assert.Contains("""[node name="ShedVisual" parent="NavigationRegion3D/FarmShed" """, tscnText)

    let barnRx = Regex("""\[node name="BarnOutbuilding" type="Node3D" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
    let barnMatch = barnRx.Match(tscnText)
    Assert.True(barnMatch.Success, "BarnOutbuilding Node3D missing under NavigationRegion3D")
    Assert.Contains("""[node name="ShellVisual" parent="NavigationRegion3D/BarnOutbuilding" """, tscnText)
    Assert.Contains("""[node name="RoofVisual" parent="NavigationRegion3D/BarnOutbuilding" """, tscnText)

    let wallsRx = Regex("""\[node name="WallsBody" type="StaticBody3D" parent="NavigationRegion3D/BarnOutbuilding"\]([\s\S]*?)(?=\n\[node )""")
    let wallsMatch = wallsRx.Match(tscnText)
    Assert.True(wallsMatch.Success, "BarnOutbuilding/WallsBody StaticBody3D missing")
    Assert.Contains("collision_layer = 4", wallsMatch.Value)
    Assert.Contains("collision_mask = 0", wallsMatch.Value)
    Assert.Contains("""[node name="NorthWall" type="CollisionShape3D" parent="NavigationRegion3D/BarnOutbuilding/WallsBody"]""", tscnText)
    Assert.Contains("""[node name="SouthWestWall" type="CollisionShape3D" parent="NavigationRegion3D/BarnOutbuilding/WallsBody"]""", tscnText)
    Assert.Contains("""[node name="SouthEastWall" type="CollisionShape3D" parent="NavigationRegion3D/BarnOutbuilding/WallsBody"]""", tscnText)

    let floorRx = Regex("""\[node name="FloorBody" type="StaticBody3D" parent="NavigationRegion3D/BarnOutbuilding"\]([\s\S]*?)(?=\n\[node )""")
    let floorMatch = floorRx.Match(tscnText)
    Assert.True(floorMatch.Success, "BarnOutbuilding/FloorBody StaticBody3D missing")
    Assert.Contains("collision_layer = 1", floorMatch.Value)
    Assert.Contains("collision_mask = 0", floorMatch.Value)

    let areaRx = Regex("""\[node name="InteriorCutawayArea" type="Area3D" parent="NavigationRegion3D/BarnOutbuilding"\]([\s\S]*?)(?=\n\[node )""")
    let areaMatch = areaRx.Match(tscnText)
    Assert.True(areaMatch.Success, "BarnOutbuilding/InteriorCutawayArea Area3D missing")
    Assert.Contains($"script = ExtResource(\"{cutawayScriptId.Value}\")", areaMatch.Value)
    Assert.Contains("collision_layer = 0", areaMatch.Value)
    Assert.Contains("collision_mask = 2", areaMatch.Value)
    Assert.Contains("monitoring = true", areaMatch.Value)
    Assert.Contains("monitorable = false", areaMatch.Value)

    // Cutaway roof must carry zero colliders under RoofVisual
    Assert.DoesNotContain("""parent="NavigationRegion3D/BarnOutbuilding/RoofVisual""", tscnText)

    // 4. AC-2: SoldierActor.tscn carries monitorable Area3D presence volume on layer 2
    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let presenceRx = Regex("""\[node name="PresenceArea" type="Area3D" parent="."\]([\s\S]*?)(?=\n\[node )""")
    let presenceMatch = presenceRx.Match(soldierTscn)
    Assert.True(presenceMatch.Success, "SoldierActor.tscn missing PresenceArea Area3D")
    Assert.Contains("collision_layer = 2", presenceMatch.Value)
    Assert.Contains("collision_mask = 0", presenceMatch.Value)
    Assert.Contains("monitoring = false", presenceMatch.Value)
    Assert.Contains("monitorable = true", presenceMatch.Value)
    Assert.Contains("""[node name="PresenceShape" type="CollisionShape3D" parent="PresenceArea"]""", soldierTscn)

    // 5. AC-2: Re-baked NavigationMesh_farmstead extends through doorway onto BarnOutbuilding interior floor
    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success, "NavigationMesh_farmstead missing vertices")
    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts =
        [| for i in 0 .. 3 .. coords.Length - 3 ->
               coords.[i], coords.[i + 1], coords.[i + 2] |]

    let hasInteriorWalkable =
        verts |> Array.exists (fun (vx, vy, vz) ->
            vx >= 6.0f && vx <= 11.0f && vz >= -17.2f && vz <= -13.8f && vy >= -0.1f && vy < 1.0f)
    let hasDoorwayWalkable =
        verts |> Array.exists (fun (vx, vy, vz) ->
            vx >= 7.7f && vx <= 9.3f && vz >= -13.6f && vz <= -12.6f && vy >= -0.1f && vy < 1.0f)
    Assert.True(hasInteriorWalkable, "Expected baked NavigationMesh vertices on BarnOutbuilding interior floor (vy < 1.0)")
    Assert.True(hasDoorwayWalkable, "Expected baked NavigationMesh vertices extending through southern doorway threshold")

let private pointToSegmentDistanceSqXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) =
    let abx = bx - ax
    let abz = bz - az
    let apx = px - ax
    let apz = pz - az
    let lenSq = abx * abx + abz * abz
    let t =
        if lenSq <= 1e-8f then 0.0f
        else Math.Clamp((apx * abx + apz * abz) / lenSq, 0.0f, 1.0f)
    let cx = ax + t * abx - px
    let cz = az + t * abz - pz
    cx * cx + cz * cz

let private pointInTriangleXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    let sign (x1: float32) (z1: float32) (x2: float32) (z2: float32) (x3: float32) (z3: float32) =
        (x1 - x3) * (z2 - z3) - (x2 - x3) * (z1 - z3)
    let d1 = sign px pz ax az bx bz
    let d2 = sign px pz bx bz cx cz
    let d3 = sign px pz cx cz ax az
    let hasNeg = (d1 < -1e-5f) || (d2 < -1e-5f) || (d3 < -1e-5f)
    let hasPos = (d1 > 1e-5f) || (d2 > 1e-5f) || (d3 > 1e-5f)
    not (hasNeg && hasPos)

let private pointToTriangleDistanceXZ (px: float32) (pz: float32) (ax: float32) (az: float32) (bx: float32) (bz: float32) (cx: float32) (cz: float32) =
    if pointInTriangleXZ px pz ax az bx bz cx cz then
        0.0f
    else
        let d1 = pointToSegmentDistanceSqXZ px pz ax az bx bz
        let d2 = pointToSegmentDistanceSqXZ px pz bx bz cx cz
        let d3 = pointToSegmentDistanceSqXZ px pz cx cz ax az
        MathF.Sqrt(MathF.Min(d1, MathF.Min(d2, d3)))

let private decodeGridMapCells (gmBlock: string) =
    let m = Regex("""PackedInt32Array\(([^)]+)\)""").Match(gmBlock)
    if not m.Success then
        Array.empty
    else
        let raw =
            m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
        // Godot 4 GridMap cell array encodes 3 ints per cell: (packed_xy, packed_z_and_item_hi, item_and_rot)
        // Decode cell world XZ center from 16-bit signed coordinates packed into Godot's GridMap cell format:
        // First int: low 16 bits = x (signed int16), high 16 bits = y (signed int16)
        // Second int: low 16 bits = z (signed int16)
        [| for i in 0 .. 3 .. raw.Length - 3 do
               let xy = raw.[i]
               let zWord = raw.[i + 1]
               let ix = int (int16 (xy &&& 0xFFFF))
               let iz = int (int16 (zWord &&& 0xFFFF))
               yield float32 ix + 0.5f, float32 iz + 0.5f |]

[<Fact>]
let ``Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh`` () =
    let repoRoot = findRepoRoot ()
    let envDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Environment")
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // 1. AC-1: Zero remaining greybox BoxMesh sub-resources anywhere in FarmsteadSlice1.tscn
    Assert.DoesNotContain("""type="BoxMesh" """, tscnText)
    Assert.DoesNotContain("""BoxMesh(""", tscnText)

    // 2. AC-1: Rural UK dressing .glb props + StandardMaterial3D .tres + .glb.import + PROVENANCE.md
    let propSpecs =
        [ "uk_field_gatepost.glb", [ "mat_uk_weathered_timber.tres"; "mat_uk_ironwork.tres" ]
          "uk_yard_trough.glb", [ "mat_uk_farm_stone.tres"; "mat_uk_ironwork.tres" ]
          "uk_hay_bale_stack.glb", [ "mat_uk_straw_bale.tres"; "mat_uk_weathered_timber.tres" ] ]

    for matName in [ "mat_uk_straw_bale.tres"; "mat_uk_ironwork.tres"; "mat_uk_weathered_timber.tres"; "mat_uk_farm_stone.tres" ] do
        let matPath = Path.Combine(envDir, matName)
        Assert.True(File.Exists(matPath), $"Missing StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    for glbName, expectedMats in propSpecs do
        let glbPath = Path.Combine(envDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing rural prop .glb asset: {glbPath}")
        use fs = File.OpenRead(glbPath)
        use br = new BinaryReader(fs)
        Assert.Equal(0x46546C67u, br.ReadUInt32())

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        for matName in expectedMats do
            Assert.Contains($"\"use_external/path\": \"res://Assets/Environment/{matName}\"", importText)

        Assert.Contains($"""path="res://Assets/Environment/{glbName}" """, tscnText)

    let provenanceText = File.ReadAllText(Path.Combine(envDir, "PROVENANCE.md"))
    Assert.Contains("uk_field_gatepost.glb", provenanceText)
    Assert.Contains("uk_yard_trough.glb", provenanceText)
    Assert.Contains("uk_hay_bale_stack.glb", provenanceText)

    // 3. AC-1: Overcast UK WorldEnvironment and DirectionalLight3D polish wired in FarmsteadSlice1.tscn
    let envSubRx = Regex("""\[sub_resource type="Environment" id="Environment_uk"\]([\s\S]*?)(?=\n\[)""")
    let envMatch = envSubRx.Match(tscnText)
    Assert.True(envMatch.Success, "Environment_uk sub_resource missing")
    Assert.Contains("tonemap_mode =", envMatch.Value)
    Assert.Contains("ssao_enabled = true", envMatch.Value)

    let dirLightRx = Regex("""\[node name="DirectionalLight3D" type="DirectionalLight3D" parent="\."\]([\s\S]*?)(?=\n\[node )""")
    let dirLightMatch = dirLightRx.Match(tscnText)
    Assert.True(dirLightMatch.Success, "DirectionalLight3D node missing")
    Assert.Contains("shadow_enabled = true", dirLightMatch.Value)
    Assert.Contains("light_color =", dirLightMatch.Value)
    Assert.Contains("light_energy =", dirLightMatch.Value)

    // 4. AC-2: Every DefaultSlice1Config spawn, waypoint, PatrolRetreatExit, and cutaway interior projects <= 0.6m XZ onto NavigationMesh_farmstead
    let navRx = Regex("""\[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"\]([\s\S]*?)(?=\n\[)""")
    let navMatch = navRx.Match(tscnText)
    Assert.True(navMatch.Success, "NavigationMesh_farmstead sub_resource missing")
    let vertsMatch = Regex("""vertices = PackedVector3Array\(([^)]+)\)""").Match(navMatch.Value)
    let polysMatch = Regex("""polygons = \[([\s\S]*?)\]""").Match(navMatch.Value)
    Assert.True(vertsMatch.Success && polysMatch.Success, "NavigationMesh_farmstead must have baked vertices and polygons")

    let coords = parseFloatArray vertsMatch.Groups.[1].Value
    let verts =
        [| for i in 0 .. 3 .. coords.Length - 3 ->
               coords.[i], coords.[i + 2] |]

    let triangles =
        Regex.Matches(polysMatch.Groups.[1].Value, @"PackedInt32Array\(([^)]+)\)")
        |> Seq.cast<Match>
        |> Seq.collect (fun m ->
            let idx =
                m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
            [| for k in 1 .. idx.Length - 2 -> idx.[0], idx.[k], idx.[k + 1] |])
        |> Seq.toArray

    Assert.True(triangles.Length >= 20, $"Expected at least 20 navmesh triangles, got {triangles.Length}")

    let config = Interop.DefaultSlice1Config()
    let requiredWalkablePoints =
        [| for s in config.Soldiers -> $"soldier:{s.Id}", s.Position.X, s.Position.Z
           for p in config.Patrol -> $"patrol_spawn:{p.Id}", p.Position.X, p.Position.Z
           for p in config.Patrol do
               for wi, wp in p.Waypoints |> Array.indexed ->
                   $"patrol_wp:{p.Id}[{wi}]", wp.X, wp.Z
           yield "PatrolRetreatExit", config.PatrolRetreatExit.X, config.PatrolRetreatExit.Z
           yield "BarnOutbuilding_doorway", 8.5f, -13.2f
           yield "BarnOutbuilding_interior", 8.5f, -15.5f |]

    for label, px, pz in requiredWalkablePoints do
        let minDist =
            triangles
            |> Array.map (fun (i0, i1, i2) ->
                let ax, az = verts.[i0]
                let bx, bz = verts.[i1]
                let cx, cz = verts.[i2]
                pointToTriangleDistanceXZ px pz ax az bx bz cx cz)
            |> Array.min
        Assert.True(
            minDist <= 0.6f,
            $"Point {label} at ({px}, {pz}) is {minDist:F3}m XZ from nearest baked NavigationMesh triangle (limit 0.6m)")

    // 5. AC-2: Verify DefaultSlice1Config spawns/waypoints/retreat-exit do not overlap Obstacles (layer 4) or Cover (layer 16) footprints
    let gridMapRx = Regex("""\[node name="CoverGridMap" type="GridMap" parent="NavigationRegion3D"\]([\s\S]*?)(?=\n\[node )""")
    let gmMatch = gridMapRx.Match(tscnText)
    Assert.True(gmMatch.Success, "CoverGridMap missing")
    let coverCells = decodeGridMapCells gmMatch.Value
    Assert.True(coverCells.Length > 0, "CoverGridMap must have placed cells")

    let slice1NavPoints =
        [| for s in config.Soldiers -> $"soldier:{s.Id}", s.Position.X, s.Position.Z
           for p in config.Patrol -> $"patrol_spawn:{p.Id}", p.Position.X, p.Position.Z
           for p in config.Patrol do
               for wi, wp in p.Waypoints |> Array.indexed ->
                   $"patrol_wp:{p.Id}[{wi}]", wp.X, wp.Z
           yield "PatrolRetreatExit", config.PatrolRetreatExit.X, config.PatrolRetreatExit.Z |]

    for label, px, pz in slice1NavPoints do
        let inFarmShed = px >= -6.0f && px <= 0.0f && pz >= -12.25f && pz <= -7.75f
        Assert.False(inFarmShed, $"{label} overlaps FarmShed Obstacles footprint")
        let inBarn = px >= 5.0f && px <= 12.0f && pz >= -18.0f && pz <= -13.0f
        Assert.False(inBarn, $"{label} overlaps BarnOutbuilding footprint")
        let inWestBank = px >= -8.25f && px <= -5.75f && pz >= 13.5f && pz <= 25.5f
        let inEastBank = px >= 5.75f && px <= 8.25f && pz >= 13.5f && pz <= 25.5f
        Assert.False(inWestBank || inEastBank, $"{label} overlaps SunkenLaneBank Cover footprint")
        let overlapsCoverCell =
            coverCells |> Array.exists (fun (cx, cz) -> MathF.Abs(px - cx) < 0.65f && MathF.Abs(pz - cz) < 0.65f)
        Assert.False(overlapsCoverCell, $"{label} overlaps CoverGridMap Cover cell")

    // 6. AC-1: StayBehind.Core assembly has zero GodotSharp dependency
    let referencedNames =
        typeof<SimulationState>.Assembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)
    Assert.DoesNotContain(referencedNames, fun name -> not (isNull name) && name.Contains("GodotSharp"))

