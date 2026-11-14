module StayBehind.Core.Tests.RiggedSoldiersGearTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Security.Cryptography
open System.Text
open System.Text.Json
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

let private readGlbJson (glbPath: string) =
    use fs = File.OpenRead(glbPath)
    use br = new BinaryReader(fs)
    let magic = br.ReadUInt32()
    Assert.Equal(0x46546C67u, magic) // "glTF"
    let version = br.ReadUInt32()
    Assert.Equal(2u, version)
    let _totalLength = br.ReadUInt32()
    let chunkLength = br.ReadInt32()
    let chunkType = br.ReadUInt32()
    Assert.Equal(0x4E4F534Au, chunkType) // "JSON"
    let jsonBytes = br.ReadBytes(chunkLength)
    Encoding.UTF8.GetString(jsonBytes)

let private requiredHumanoidBones =
    [ "Hips"
      "Spine"
      "Chest"
      "UpperChest"
      "Neck"
      "Head"
      "LeftUpperArm"
      "LeftLowerArm"
      "LeftHand"
      "RightUpperArm"
      "RightLowerArm"
      "RightHand"
      "LeftUpperLeg"
      "LeftLowerLeg"
      "LeftFoot"
      "RightUpperLeg"
      "RightLowerLeg"
      "RightFoot" ]

[<Fact>]
let ``StayBehind_Core_and_Interop_remain_unmodified_in_Phase_06`` () =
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
let ``Soldier_and_Patrol_actors_replace_capsules_with_SkeletonProfileHumanoid_glb_rigs_and_AnimationTree`` () =
    let repoRoot = findRepoRoot ()
    let charsDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Characters")
    Assert.True(Directory.Exists(charsDir), $"Missing Characters asset directory: {charsDir}")

    // 1. AC-2: Valid binary glTF 2.0 rigged humanoid .glb models with SkeletonProfileHumanoid joints
    let rigSpecs =
        [ "uk_soldier.glb", [ "mat_uk_uniform.tres"; "mat_uk_accent.tres"; "mat_skin_tone.tres"; "mat_boots_leather.tres" ]
          "patrol_soldier.glb", [ "mat_patrol_uniform.tres"; "mat_patrol_accent.tres"; "mat_skin_tone.tres"; "mat_boots_leather.tres" ] ]

    for glbName, expectedMats in rigSpecs do
        let glbPath = Path.Combine(charsDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing rigged character .glb: {glbPath}")
        let gltfJson = readGlbJson glbPath
        use doc = JsonDocument.Parse(gltfJson)
        let root = doc.RootElement

        let mutable skinsElem = Unchecked.defaultof<JsonElement>
        Assert.True(root.TryGetProperty("skins", &skinsElem) && skinsElem.GetArrayLength() >= 1, $"{glbName} must contain at least one glTF skin")

        let mutable meshesElem = Unchecked.defaultof<JsonElement>
        Assert.True(root.TryGetProperty("meshes", &meshesElem) && meshesElem.GetArrayLength() >= 1, $"{glbName} must contain at least one glTF mesh")

        let mutable nodesElem = Unchecked.defaultof<JsonElement>
        Assert.True(root.TryGetProperty("nodes", &nodesElem), $"{glbName} must contain nodes")

        let nodeNames =
            [ for node in nodesElem.EnumerateArray() do
                  let mutable nameProp = Unchecked.defaultof<JsonElement>
                  if node.TryGetProperty("name", &nameProp) then
                      yield nameProp.GetString() ]
            |> Set.ofList

        for bone in requiredHumanoidBones do
            Assert.Contains(bone, nodeNames)

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        Assert.Contains("humanoid_bonemap.tres", importText)
        for matName in expectedMats do
            Assert.Contains($"\"use_external/path\": \"res://Assets/Characters/{matName}\"", importText)

    // 2. AC-2: BoneMap referencing SkeletonProfileHumanoid
    let boneMapPath = Path.Combine(charsDir, "humanoid_bonemap.tres")
    Assert.True(File.Exists(boneMapPath), $"Missing BoneMap resource: {boneMapPath}")
    let boneMapText = File.ReadAllText(boneMapPath)
    Assert.Contains("""[gd_resource type="BoneMap" """, boneMapText)
    Assert.Contains("SkeletonProfileHumanoid", boneMapText)
    for bone in requiredHumanoidBones do
        Assert.Contains($"bone_map/{bone} =", boneMapText)

    // 3. AC-2: Mixamo-compatible "In Place" .fbx clips and AnimationLibrary .tres with idle & move
    for fbxName in [ "idle.fbx"; "move.fbx" ] do
        let fbxPath = Path.Combine(charsDir, fbxName)
        Assert.True(File.Exists(fbxPath), $"Missing Mixamo-compatible FBX clip: {fbxPath}")
        let header = File.ReadAllBytes(fbxPath)
        Assert.True(header.Length > 64, $"{fbxName} appears empty")
        let magic = Encoding.ASCII.GetString(header, 0, 20)
        Assert.Equal("Kaydara FBX Binary  ", magic)

        let fbxImportPath = fbxPath + ".import"
        Assert.True(File.Exists(fbxImportPath), $"Missing .fbx.import file: {fbxImportPath}")

    let animLibPath = Path.Combine(charsDir, "humanoid_locomotion.tres")
    Assert.True(File.Exists(animLibPath), $"Missing AnimationLibrary resource: {animLibPath}")
    let animLibText = File.ReadAllText(animLibPath)
    Assert.Contains("""[gd_resource type="AnimationLibrary" """, animLibText)
    Assert.Contains("&\"idle\"", animLibText)
    Assert.Contains("&\"move\"", animLibText)

    // 4. AC-2: External StandardMaterial3D .tres uniform materials and PROVENANCE.md
    let expectedMaterialFiles =
        [ "mat_uk_uniform.tres"
          "mat_uk_accent.tres"
          "mat_patrol_uniform.tres"
          "mat_patrol_accent.tres"
          "mat_skin_tone.tres"
          "mat_boots_leather.tres" ]

    for matName in expectedMaterialFiles do
        let matPath = Path.Combine(charsDir, matName)
        Assert.True(File.Exists(matPath), $"Missing character StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    let provenancePath = Path.Combine(charsDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Missing PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)
    for assetName in [ "uk_soldier.glb"; "patrol_soldier.glb"; "humanoid_bonemap.tres"; "idle.fbx"; "move.fbx"; "humanoid_locomotion.tres" ] do
        Assert.Contains(assetName, provenanceText)

    // 5. AC-3: SoldierActor.tscn & PatrolActor.tscn remove capsules, wire CharacterRig + AnimationPlayer + active AnimationTree, preserve gizmos & colliders
    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let patrolTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "PatrolActor.tscn"))

    Assert.DoesNotContain("CapsuleMesh_soldier", soldierTscn)
    Assert.DoesNotContain("""type="CapsuleMesh" """, soldierTscn)
    Assert.DoesNotContain("CapsuleMesh_patrol", patrolTscn)
    Assert.DoesNotContain("""type="CapsuleMesh" """, patrolTscn)

    for label, tscnText, expectedGlb, expectedLayer in
        [ "SoldierActor.tscn", soldierTscn, "uk_soldier.glb", "2"
          "PatrolActor.tscn", patrolTscn, "patrol_soldier.glb", "8" ] do
        Assert.Contains($"""path="res://Assets/Characters/{expectedGlb}" """, tscnText)
        Assert.Contains("""path="res://Assets/Characters/humanoid_locomotion.tres" """, tscnText)
        Assert.Contains("""[node name="CharacterRig" type="Node3D" parent="."]""", tscnText)
        Assert.Contains("""[node name="Model" parent="CharacterRig" """, tscnText)
        Assert.Contains("""[node name="AnimationPlayer" type="AnimationPlayer" parent="CharacterRig"]""", tscnText)
        Assert.Contains("""[node name="AnimationTree" type="AnimationTree" parent="CharacterRig"]""", tscnText)
        Assert.Contains("""type="AnimationNodeStateMachine" """, tscnText)
        Assert.Contains("active = true", tscnText)
        Assert.Contains("states/idle/node =", tscnText)
        Assert.Contains("states/move/node =", tscnText)
        Assert.Contains("""[node name="CoverIndicator" type="MeshInstance3D" parent="."]""", tscnText)
        Assert.Contains("""[node name="Label3D" type="Label3D" parent="."]""", tscnText)

        let selRx = Regex("""\[node name="SelectionBody" type="StaticBody3D" parent="\."\]([\s\S]*?)(?=\n\[node )""")
        let selMatch = selRx.Match(tscnText)
        Assert.True(selMatch.Success, $"{label} missing SelectionBody")
        Assert.Contains($"collision_layer = {expectedLayer}", selMatch.Value)

    Assert.Contains("""[node name="SelectionRing" type="MeshInstance3D" parent="."]""", soldierTscn)
    Assert.Contains("""[node name="FocusReticle" type="MeshInstance3D" parent="."]""", patrolTscn)

    let presenceRx = Regex("""\[node name="PresenceArea" type="Area3D" parent="\."\]([\s\S]*?)(?=\n\[node )""")
    let presenceMatch = presenceRx.Match(soldierTscn)
    Assert.True(presenceMatch.Success, "SoldierActor.tscn missing PresenceArea Area3D")
    Assert.Contains("collision_layer = 2", presenceMatch.Value)
    Assert.Contains("""[node name="PresenceShape" type="CollisionShape3D" parent="PresenceArea"]""", soldierTscn)

    // 6. AC-4: ActorPresenter drives CharacterRig yaw and AnimationTree idle/move transitions
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("CharacterRig", presenterText)
    Assert.Contains("AnimationTree", presenterText)
    Assert.Contains("parameters/playback", presenterText)
    Assert.Contains("\"idle\"", presenterText)
    Assert.Contains("\"move\"", presenterText)

[<Fact>]
let ``Humanoid_animation_library_and_ActorPresenter_drive_cover_fire_downed_and_HpRatio_limp_states`` () =
    let repoRoot = findRepoRoot ()
    let charsDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Characters")

    // 1. AC-1: Mixamo-schema "In Place" .fbx clips and AnimationLibrary .tres for cover, fire, and downed
    for fbxName in [ "idle.fbx"; "move.fbx"; "cover.fbx"; "fire.fbx"; "downed.fbx" ] do
        let fbxPath = Path.Combine(charsDir, fbxName)
        Assert.True(File.Exists(fbxPath), $"Missing Mixamo-compatible FBX clip: {fbxPath}")
        let header = File.ReadAllBytes(fbxPath)
        Assert.True(header.Length > 64, $"{fbxName} appears empty")
        let magic = Encoding.ASCII.GetString(header, 0, 20)
        Assert.Equal("Kaydara FBX Binary  ", magic)

        let fbxImportPath = fbxPath + ".import"
        Assert.True(File.Exists(fbxImportPath), $"Missing .fbx.import file: {fbxImportPath}")

    let animLibPath = Path.Combine(charsDir, "humanoid_locomotion.tres")
    Assert.True(File.Exists(animLibPath), $"Missing AnimationLibrary resource: {animLibPath}")
    let animLibText = File.ReadAllText(animLibPath)
    for clip in [ "idle"; "move"; "cover"; "fire"; "downed" ] do
        Assert.Contains($"&\"{clip}\"", animLibText)

    let provenanceText = File.ReadAllText(Path.Combine(charsDir, "PROVENANCE.md"))
    for assetName in [ "cover.fbx"; "fire.fbx"; "downed.fbx" ] do
        Assert.Contains(assetName, provenanceText)

    // 2. AC-1: SoldierActor.tscn and PatrolActor.tscn wire cover, fire, downed states and TimeScale move_speed_scale
    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let patrolTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "PatrolActor.tscn"))

    for label, tscnText in [ "SoldierActor.tscn", soldierTscn; "PatrolActor.tscn", patrolTscn ] do
        for stateName in [ "idle"; "move"; "cover"; "fire"; "downed" ] do
            Assert.True(
                tscnText.Contains($"states/{stateName}/node ="),
                $"{label} missing AnimationTree state '{stateName}'")

        Assert.True(
            tscnText.Contains("""type="AnimationNodeTimeScale" """),
            $"{label} missing AnimationNodeTimeScale node in AnimationTree")
        Assert.True(
            tscnText.Contains("move_speed_scale"),
            $"{label} missing move_speed_scale parameter node in AnimationTree")

    // 3. AC-2: ActorPresenter removes legacy capsule tilt/squash hacks and drives state priority + HpRatio limp scaling
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)

    Assert.DoesNotContain("new Vector3(0.0f, 0.0f, 90.0f)", presenterText)
    Assert.DoesNotContain("Mathf.Pi * 0.5f", presenterText)
    Assert.DoesNotContain("new Vector3(1.12f, 0.56f, 1.12f)", presenterText)
    Assert.DoesNotContain("new Vector3(1.05f, 0.72f, 1.05f)", presenterText)
    Assert.DoesNotContain("new Vector3(0.0f, 0.14f, 0.0f)", presenterText)

    for requiredToken in
        [ "\"idle\""
          "\"move\""
          "\"cover\""
          "\"fire\""
          "\"downed\""
          "parameters/move/move_speed_scale/scale"
          "SimEventKind.ShotFired"
          "HpRatio"
          "IsSprinting"
          "SoldierStance.Kneeling"
          "GetActorAnimState"
          "GetActorMoveSpeedScale"
          "0.25f"
          "1.45f" ] do
        Assert.Contains(requiredToken, presenterText)

[<Fact>]
let ``Soldier_and_Patrol_actors_attach_glb_rifles_via_RightHand_BoneAttachment3D_with_MuzzlePoint`` () =
    let repoRoot = findRepoRoot ()
    let gearDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Gear")
    Assert.True(Directory.Exists(gearDir), $"Missing Gear asset directory: {gearDir}")

    // 1. AC-1: Valid binary glTF 2.0 rifle .glb assets and .glb.import external material remappings
    let rifleSpecs =
        [ "uk_service_rifle.glb", [ "mat_gunmetal_steel.tres"; "mat_rifle_polymer_olive.tres" ]
          "patrol_ak_rifle.glb", [ "mat_gunmetal_steel.tres"; "mat_ak_timber_furniture.tres" ] ]

    for glbName, expectedMats in rifleSpecs do
        let glbPath = Path.Combine(gearDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing rifle .glb: {glbPath}")
        let gltfJson = readGlbJson glbPath
        use doc = JsonDocument.Parse(gltfJson)
        let root = doc.RootElement

        let mutable meshesElem = Unchecked.defaultof<JsonElement>
        Assert.True(root.TryGetProperty("meshes", &meshesElem) && meshesElem.GetArrayLength() >= 1, $"{glbName} must contain at least one glTF mesh")

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        for matName in expectedMats do
            Assert.Contains($"\"use_external/path\": \"res://Assets/Gear/{matName}\"", importText)

    // 2. AC-1: External StandardMaterial3D .tres weapon materials and PROVENANCE.md
    for matName in [ "mat_gunmetal_steel.tres"; "mat_rifle_polymer_olive.tres"; "mat_ak_timber_furniture.tres" ] do
        let matPath = Path.Combine(gearDir, matName)
        Assert.True(File.Exists(matPath), $"Missing weapon StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    let provenancePath = Path.Combine(gearDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Missing PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)
    for assetName in [ "uk_service_rifle.glb"; "patrol_ak_rifle.glb"; "mat_gunmetal_steel.tres"; "mat_rifle_polymer_olive.tres"; "mat_ak_timber_furniture.tres" ] do
        Assert.Contains(assetName, provenanceText)

    // 3. AC-2: SoldierActor.tscn and PatrolActor.tscn wire RifleAttachment BoneAttachment3D (RightHand), rifle .glb, and MuzzlePoint
    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let patrolTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "PatrolActor.tscn"))

    for label, tscnText, expectedGlb in
        [ "SoldierActor.tscn", soldierTscn, "uk_service_rifle.glb"
          "PatrolActor.tscn", patrolTscn, "patrol_ak_rifle.glb" ] do
        Assert.Contains($"""path="res://Assets/Gear/{expectedGlb}" """, tscnText)
        Assert.Contains("""[node name="RifleAttachment" type="BoneAttachment3D" parent="CharacterRig"]""", tscnText)

        let attachRx = Regex("""\[node name="RifleAttachment" type="BoneAttachment3D" parent="CharacterRig"\]([\s\S]*?)(?=\n\[node )""")
        let attachMatch = attachRx.Match(tscnText)
        Assert.True(attachMatch.Success, $"{label} missing RifleAttachment BoneAttachment3D block")
        Assert.Contains("""bone_name = "RightHand" """, attachMatch.Value.Replace("\n", " "))
        Assert.Contains("use_external_skeleton = true", attachMatch.Value)
        Assert.Contains("""external_skeleton = NodePath("../Model/GeneralSkeleton")""", attachMatch.Value)

        Assert.Contains("""[node name="RifleMesh" parent="CharacterRig/RifleAttachment" """, tscnText)
        Assert.Contains("""[node name="MuzzlePoint" type="Node3D" parent="CharacterRig/RifleAttachment"]""", tscnText)

    // 4. AC-3: ActorPresenter originates ShotFired tracers from MuzzlePoint.GlobalPosition and binds RifleAttachment defensively
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("MuzzlePoint", presenterText)
    Assert.Contains("GlobalPosition", presenterText)
    Assert.Contains("RifleAttachment", presenterText)
    Assert.Contains("BoneAttachment3D", presenterText)
    Assert.Contains("Skeleton3D", presenterText)

[<Fact>]
let ``Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash`` () =
    let repoRoot = findRepoRoot ()
    let gearDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Gear")
    Assert.True(Directory.Exists(gearDir), $"Missing Gear asset directory: {gearDir}")

    // 1. AC-1: Valid binary glTF 2.0 bergen .glb assets, external StandardMaterial3D .tres materials, .glb.import remappings, and PROVENANCE.md
    let expectedBergenMats = [ "mat_uk_bergen_canvas.tres"; "mat_uk_webbing_strap.tres" ]

    for matName in expectedBergenMats do
        let matPath = Path.Combine(gearDir, matName)
        Assert.True(File.Exists(matPath), $"Missing bergen StandardMaterial3D asset: {matPath}")
        let matText = File.ReadAllText(matPath)
        Assert.Contains("""[gd_resource type="StandardMaterial3D" """, matText)

    for glbName in [ "uk_bergen_pack.glb"; "uk_bergen_stash.glb" ] do
        let glbPath = Path.Combine(gearDir, glbName)
        Assert.True(File.Exists(glbPath), $"Missing bergen .glb: {glbPath}")
        let gltfJson = readGlbJson glbPath
        use doc = JsonDocument.Parse(gltfJson)
        let root = doc.RootElement

        let mutable meshesElem = Unchecked.defaultof<JsonElement>
        Assert.True(root.TryGetProperty("meshes", &meshesElem) && meshesElem.GetArrayLength() >= 1, $"{glbName} must contain at least one glTF mesh")

        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), $"Missing .glb.import file: {importPath}")
        let importText = File.ReadAllText(importPath)
        Assert.DoesNotContain("_subresources={}", importText)
        Assert.Contains("\"use_external/enabled\": true", importText)
        for matName in expectedBergenMats do
            Assert.Contains($"\"use_external/path\": \"res://Assets/Gear/{matName}\"", importText)

    let provenancePath = Path.Combine(gearDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Missing PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)
    for assetName in [ "uk_bergen_pack.glb"; "uk_bergen_stash.glb"; "mat_uk_bergen_canvas.tres"; "mat_uk_webbing_strap.tres" ] do
        Assert.Contains(assetName, provenanceText)

    // 2. AC-2: SoldierActor.tscn configures BergenAttachment (BoneAttachment3D on UpperChest/Chest) instancing uk_bergen_pack.glb
    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let patrolTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "PatrolActor.tscn"))
    let stashTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "BergenStashActor.tscn"))

    Assert.Contains("""path="res://Assets/Gear/uk_bergen_pack.glb" """, soldierTscn)
    Assert.Contains("""[node name="BergenAttachment" type="BoneAttachment3D" parent="CharacterRig"]""", soldierTscn)

    let bergenAttachRx = Regex("""\[node name="BergenAttachment" type="BoneAttachment3D" parent="CharacterRig"\]([\s\S]*?)(?=\n\[node )""")
    let bergenAttachMatch = bergenAttachRx.Match(soldierTscn)
    Assert.True(bergenAttachMatch.Success, "SoldierActor.tscn missing BergenAttachment BoneAttachment3D block")
    let bergenAttachFlat = bergenAttachMatch.Value.Replace("\n", " ")
    Assert.True(
        bergenAttachFlat.Contains("""bone_name = "UpperChest" """) || bergenAttachFlat.Contains("""bone_name = "Chest" """),
        "BergenAttachment must bind to UpperChest or Chest")
    Assert.Contains("use_external_skeleton = true", bergenAttachMatch.Value)
    Assert.Contains("""external_skeleton = NodePath("../Model/GeneralSkeleton")""", bergenAttachMatch.Value)
    Assert.Contains("""[node name="BergenMesh" parent="CharacterRig/BergenAttachment" """, soldierTscn)

    // 3. AC-2: BergenStashActor.tscn removes BoxMesh_bergen_pack, instances uk_bergen_stash.glb, preserves InteractionBody & Label3D
    Assert.DoesNotContain("BoxMesh_bergen_pack", stashTscn)
    Assert.DoesNotContain("""type="BoxMesh" """, stashTscn)
    Assert.Contains("""path="res://Assets/Gear/uk_bergen_stash.glb" """, stashTscn)
    Assert.Contains("""[node name="RucksackStashMesh" parent="." """, stashTscn)

    let interactionRx = Regex("""\[node name="InteractionBody" type="StaticBody3D" parent="\."\]([\s\S]*?)(?=\n\[node )""")
    let interactionMatch = interactionRx.Match(stashTscn)
    Assert.True(interactionMatch.Success, "BergenStashActor.tscn missing InteractionBody StaticBody3D")
    Assert.Contains("collision_layer = 32", interactionMatch.Value)
    Assert.Contains("collision_mask = 0", interactionMatch.Value)
    Assert.Contains("metadata/bergen_cache = true", interactionMatch.Value)
    Assert.Contains("""[node name="CollisionShape3D" type="CollisionShape3D" parent="InteractionBody"]""", stashTscn)
    Assert.Contains("""[node name="Label3D" type="Label3D" parent="."]""", stashTscn)

    // Confirm zero CapsuleMesh or actor-body/bergen BoxMesh placeholders remain across all three actor scenes (CoverIndicator excepted)
    for label, tscnText in
        [ "SoldierActor.tscn", soldierTscn
          "PatrolActor.tscn", patrolTscn
          "BergenStashActor.tscn", stashTscn ] do
        Assert.False(tscnText.Contains("""type="CapsuleMesh" """), $"{label} still contains CapsuleMesh")
        let boxMatches = Regex.Matches(tscnText, """\[sub_resource type="BoxMesh" id="([^"]+)"\]""")
        for m in boxMatches do
            let id = m.Groups.[1].Value
            Assert.True(
                id = "BoxMesh_cover" || id = "BoxMesh_patrol_cover",
                $"{label} contains unexpected BoxMesh placeholder '{id}'")

    // 4. AC-3: ActorPresenter defensively binds BergenAttachment and toggles visibility via CarryingBergen
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("BergenAttachment", presenterText)
    Assert.Contains("CarryingBergen", presenterText)

[<Fact>]
let ``Soldier_overhead_health_bar_shows_red_current_vs_max_only_when_injured`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindHealthBarTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let shouldShowMethod = presenterType.GetMethod("ShouldShowHealthBar", BindingFlags.Public ||| BindingFlags.Static)
        let fillRatioMethod = presenterType.GetMethod("ComputeHealthBarFillRatio", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldShowMethod)
        Assert.NotNull(fillRatioMethod)

        let shouldShow (hp: int) (maxHp: int) =
            shouldShowMethod.Invoke(null, [| box hp; box maxHp |]) :?> bool

        let fillRatio (hp: int) (maxHp: int) =
            fillRatioMethod.Invoke(null, [| box hp; box maxHp |]) :?> float32

        // Full health: hidden, full fill ratio
        Assert.False(shouldShow 100 100)
        Assert.Equal(1.0f, fillRatio 100 100, 4)

        // Damaged / revived (< 100): visible, fractional red current vs max
        Assert.True(shouldShow 75 100)
        Assert.Equal(0.75f, fillRatio 75 100, 4)

        Assert.True(shouldShow 25 100)
        Assert.Equal(0.25f, fillRatio 25 100, 4)

        // Downed (0 HP): visible empty bar (0.0 fill), clamped safely
        Assert.True(shouldShow 0 100)
        Assert.Equal(0.0f, fillRatio 0 100, 4)
        Assert.Equal(0.0f, fillRatio -10 100, 4)
        Assert.Equal(1.0f, fillRatio 120 100, 4)
        Assert.False(shouldShow 120 100)

        let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
        let presenterText = File.ReadAllText(presenterPath)
        Assert.Contains("HealthBar", presenterText)
        Assert.Contains("fill_ratio", presenterText)
        Assert.Contains("ShouldShowHealthBar", presenterText)
        Assert.Contains("ComputeHealthBarFillRatio", presenterText)
    finally
        loadCtx.Unload()
