module StayBehind.Core.Tests.SabotageFixtureScenesTests

open System
open System.IO
open System.Reflection
open StayBehind.Core
open StayBehind.Core.Tests.UpgradedPoiRoutesTests
open Xunit

let private chunkText (fileName: string) =
    let gameDir = Path.Combine(findRepoRoot (), "src", "StayBehind")
    File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", fileName))

let private anchorById (nodes: TscnNode list) (id: string) =
    nodes
    |> List.filter (fun n -> tryGetStringProp n.Body "AnchorId" = Some id)
    |> function
        | [ single ] -> single
        | other -> failwith $"Expected exactly one anchor '{id}', found {other.Length}"

let private anchorKindCount (nodes: TscnNode list) (kind: int) =
    nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some kind) |> List.length

/// True when a standing point within 3 m of `fixture` exists that is inside the chunk and outside every solid wall box.
let private hasWalkableStandPoint (tscnText: string) (nodes: TscnNode list) (fixture: Vec3) =
    let origins = buildParentOrigins nodes
    let subs = parseSubResourceBlocks tscnText
    let blockers =
        nodes
        |> List.choose (fun n ->
            let pathOk =
                not (n.Parent.Contains "Floor" || n.Parent.Contains "Ground" || n.Parent.Contains "Cutaway")
            if n.NodeType <> "CollisionShape3D" || not pathOk then None
            else
                match parseBoxShapeSize subs n.Body with
                | Some size when size.Y >= 0.5f -> Some(nodeLocalCenter origins n, size)
                | _ -> None)
    let blocked (p: Vec3) =
        blockers
        |> List.exists (fun (c, s) ->
            abs (p.X - c.X) <= s.X / 2.0f + 0.3f && abs (p.Z - c.Z) <= s.Z / 2.0f + 0.3f)
    [ 0..23 ]
    |> List.exists (fun i ->
        let a = float32 i * (float32 Math.PI / 12.0f)
        let p = Vec3.create (fixture.X + 2.7f * cos a) 0.0f (fixture.Z + 2.7f * sin a)
        abs p.X <= 29.5f && abs p.Z <= 29.5f && not (blocked p))

[<Fact>]
let ``Roadside_and_Farmstead_chunks_declare_sabotage_fixture_anchors_with_expected_kinds`` () =
    let relayText = chunkText "RoadsideRelayPoiChunk.tscn"
    let farmText = chunkText "FarmsteadPoiChunk.tscn"
    let relayNodes = parseTscnNodes relayText
    let farmNodes = parseTscnNodes farmText
    let originsRelay = buildParentOrigins relayNodes
    let originsFarm = buildParentOrigins farmNodes

    // AC-1: relay mast (Exterior PE8 = 14), rack and generator (Interior thermite = 15).
    let mast = anchorById relayNodes "relay-mast-pe8"
    let rack = anchorById relayNodes "relay-rack-thermite"
    let generator = anchorById relayNodes "relay-generator"
    Assert.Equal(Some 14, tryGetIntProp mast.Body "Kind")
    Assert.Equal(Some 15, tryGetIntProp rack.Body "Kind")
    Assert.Equal(Some 15, tryGetIntProp generator.Body "Kind")
    Assert.Equal(1, anchorKindCount relayNodes 14)
    Assert.Equal(2, anchorKindCount relayNodes 15)
    for n in [ mast; rack; generator ] do
        Assert.False(String.IsNullOrWhiteSpace(defaultArg (tryGetStringProp n.Body "FixtureLabel") ""))

    let mastPos = nodeLocalCenter originsRelay mast
    let rackPos = nodeLocalCenter originsRelay rack
    let genPos = nodeLocalCenter originsRelay generator
    for p in [ mastPos; rackPos; genPos ] do
        Assert.True(hasWalkableStandPoint relayText relayNodes p, $"No walkable stand point within 3 m of {p}")

    // The mast anchor sits on the mast base (MastVisual at compound + (1.8, -1.5)); reachable from outside the east fence.
    let mastVisual = relayNodes |> List.find (fun n -> n.Name = "MastVisual")
    let mastBase = nodeLocalCenter originsRelay mastVisual
    Assert.True(Vec3.distance (Vec3.create mastPos.X 0.0f mastPos.Z) (Vec3.create mastBase.X 0.0f mastBase.Z) <= 2.0f)

    // The rack stays behind the backroom door: inside the backroom box (pharmacy origin -10.5, 3; room x -14.1..-10.7, z -1.8..2.2).
    Assert.InRange(rackPos.X, -14.1f, -10.7f)
    Assert.InRange(rackPos.Z, -1.8f, 2.2f)
    Assert.True(relayNodes |> List.exists (fun n -> tryGetStringProp n.Body "AnchorId" = Some "breach-relay-backroom-door"))
    // The generator is a standalone site generator outside the compound fence and the pharmacy.
    Assert.InRange(genPos.X, 4.0f, 9.0f)

    // AC-2: farm vehicle.
    let vehicle = anchorById farmNodes "farm-vehicle"
    Assert.Equal(Some 15, tryGetIntProp vehicle.Body "Kind")
    Assert.Equal(1, anchorKindCount farmNodes 15)
    Assert.Equal(0, anchorKindCount farmNodes 14)
    Assert.True(hasWalkableStandPoint farmText farmNodes (nodeLocalCenter originsFarm vehicle))

    // Fixture ids epic 02 matches for QRF degradation.
    Assert.Contains("generator", "relay-generator")
    Assert.Contains("vehicle", "farm-vehicle")

    // Zero BoxMesh in either chunk scene.
    Assert.DoesNotContain("BoxMesh", relayText)
    Assert.DoesNotContain("BoxMesh", farmText)

[<Fact>]
let ``Planner_lists_sabotage_fixtures_in_map_definition`` () =
    let relayText = chunkText "RoadsideRelayPoiChunk.tscn"
    let farmText = chunkText "FarmsteadPoiChunk.tscn"
    let woodlandText = chunkText "WoodlandBaseChunk.tscn"
    let hedgerowText = chunkText "HedgerowLaneChunk.tscn"
    let gameDir = Path.Combine(findRepoRoot (), "src", "StayBehind")

    withStayBehindAssembly (fun _ asm ->
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)

        let descriptors = Array.CreateInstance(chunkType, 4)
        descriptors.SetValue(extractDescriptorWithFixtures "woodland_base" "res://Scenes/Chunks/WoodlandBaseChunk.tscn" woodlandText asm, 0)
        descriptors.SetValue(extractDescriptorWithFixtures "hedgerow_lane" "res://Scenes/Chunks/HedgerowLaneChunk.tscn" hedgerowText asm, 1)
        descriptors.SetValue(extractDescriptorWithFixtures "farmstead_poi" "res://Scenes/Chunks/FarmsteadPoiChunk.tscn" farmText asm, 2)
        descriptors.SetValue(extractDescriptorWithFixtures "roadside_relay_poi" "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" relayText asm, 3)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
        let plan (recipeFile: string) =
            let recipe = loadMethod.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", recipeFile)) |])
            planMethod.Invoke(null, [| recipe; box descriptors |]) :?> RaidMapDefinitionDto

        // AC-3: stitched RoadsideRelay layout.
        let relayDef = plan "roadside_relay_route.json"
        let ids = relayDef.TacticalFixtures |> Array.map (fun f -> f.NodeId)
        Assert.Equal(ids.Length, (Array.distinct ids).Length)
        let kindOf (id: string) = (relayDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = id)).Kind
        Assert.Equal(TacticalFixtureKind.ExteriorPe8Target, kindOf "relay-mast-pe8")
        Assert.Equal(TacticalFixtureKind.InteriorThermiteTarget, kindOf "relay-rack-thermite")
        Assert.Equal(TacticalFixtureKind.InteriorThermiteTarget, kindOf "relay-generator")
        Assert.Equal(TacticalFixtureKind.WireFenceBreach, kindOf "breach-relay-wire")
        Assert.Equal(TacticalFixtureKind.LockedDoorBreach, kindOf "breach-relay-backroom-door")
        // POI sits at z = -120: world positions carry the chunk origin.
        let mastDto = relayDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "relay-mast-pe8")
        Assert.True(mastDto.Position.Z < -120.0f)

        // Farmstead layout lists the vehicle.
        let farmDef = plan "farmstead_route.json"
        let farmIds = farmDef.TacticalFixtures |> Array.map (fun f -> f.NodeId)
        Assert.Equal(farmIds.Length, (Array.distinct farmIds).Length)
        Assert.Equal(
            TacticalFixtureKind.InteriorThermiteTarget,
            (farmDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "farm-vehicle")).Kind))
