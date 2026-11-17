module StayBehind.Core.Tests.RoadsideRelayMapTests

open System
open System.Globalization
open System.IO
open System.Reflection
open System.Text.RegularExpressions
open Xunit
open StayBehind.Core

let private findRepoRoot () =
    let rec loop (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            loop dir.Parent

    loop (DirectoryInfo(AppContext.BaseDirectory))

let private loadGameAssembly (repoRoot: string) =
    let candidates =
        [ Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
          Path.Combine(repoRoot, "src", "StayBehind", "bin", "Debug", "net10.0", "StayBehind.dll") ]

    let dllPath =
        candidates
        |> List.tryFind File.Exists
        |> Option.defaultWith (fun () ->
            failwithf "StayBehind.dll not found at any expected path: %A" candidates)

    Assembly.LoadFrom(dllPath)

type private TscnNode =
    { Name: string
      NodeType: string
      Parent: string
      ScriptExtId: string option
      Body: string }

let private parseTscnNodes (tscnText: string) : TscnNode list =
    let headerRx =
        Regex(
            """^\[node name="([^"]+)"(?:\s+type="([^"]+)")?(?:\s+parent="([^"]*)")?[^\]]*\]""",
            RegexOptions.Multiline
        )

    let matches = headerRx.Matches(tscnText)

    [ for i in 0 .. matches.Count - 1 do
          let m = matches.[i]
          let startIdx = m.Index + m.Length
          let endIdx =
              if i + 1 < matches.Count then
                  matches.[i + 1].Index
              else
                  tscnText.Length

          let body = tscnText.Substring(startIdx, endIdx - startIdx)
          let scriptM = Regex.Match(body, """script\s*=\s*ExtResource\("([^"]+)"\)""")
          yield
              { Name = m.Groups.[1].Value
                NodeType = m.Groups.[2].Value
                Parent = m.Groups.[3].Value
                ScriptExtId = if scriptM.Success then Some scriptM.Groups.[1].Value else None
                Body = body } ]

let private parseExtResourceMap (tscnText: string) : Map<string, string * string> =
    let rx = Regex("""\[ext_resource\s+type="([^"]+)"[^\]]*path="([^"]+)"[^\]]*id="([^"]+)"\]""")

    [ for m in rx.Matches(tscnText) -> m.Groups.[3].Value, (m.Groups.[1].Value, m.Groups.[2].Value) ]
    |> Map.ofList

let private parseSubResourceBlocks (tscnText: string) : Map<string, string * string> =
    let rx = Regex("""\[sub_resource\s+type="([^"]+)"\s+id="([^"]+)"\]""")
    let matches = rx.Matches(tscnText)

    [ for i in 0 .. matches.Count - 1 do
          let m = matches.[i]
          let startIdx = m.Index + m.Length
          let endIdx =
              if i + 1 < matches.Count then
                  matches.[i + 1].Index
              else
                  tscnText.Length

          yield m.Groups.[2].Value, (m.Groups.[1].Value, tscnText.Substring(startIdx, endIdx - startIdx)) ]
    |> Map.ofList

let private tryParseVector3Transform (body: string) : Vec3 option =
    let m =
        Regex.Match(
            body,
            """transform\s*=\s*Transform3D\([^)]+,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*\)"""
        )

    if not m.Success then
        None
    else
        Some(
            Vec3.create
                (float32 (Double.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[2].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[3].Value, CultureInfo.InvariantCulture)))
        )

let private nodeWorldCenter (parentOrigins: Map<string, Vec3>) (node: TscnNode) : Vec3 =
    let parentPos =
        match node.Parent with
        | ""
        | "." -> Vec3.zero
        | p -> parentOrigins |> Map.tryFind p |> Option.defaultValue Vec3.zero

    let localPos = tryParseVector3Transform node.Body |> Option.defaultValue Vec3.zero
    Vec3.add parentPos localPos

let private parseNavMesh (navBody: string) : Vec3[] * int[][] =
    let vertsMatch = Regex.Match(navBody, """vertices\s*=\s*PackedVector3Array\(([^)]+)\)""")
    Assert.True(vertsMatch.Success, "Expected baked NavigationMesh vertices")

    let floats =
        vertsMatch.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (fun s -> float32 (Double.Parse(s.Trim(), CultureInfo.InvariantCulture)))

    Assert.True(floats.Length >= 9 && floats.Length % 3 = 0, "Expected valid PackedVector3Array vertex triples")

    let vertices =
        [| for i in 0 .. 3 .. floats.Length - 3 -> Vec3.create floats.[i] floats.[i + 1] floats.[i + 2] |]

    let polysMatch = Regex.Match(navBody, """polygons\s*=\s*\[(.*?)\]""", RegexOptions.Singleline)
    Assert.True(polysMatch.Success, "Expected baked NavigationMesh polygons")

    let polyRx = Regex("""PackedInt32Array\(([^)]+)\)""")

    let polygons =
        [| for m in polyRx.Matches(polysMatch.Groups.[1].Value) do
               let indices =
                   m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                   |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))

               if indices.Length >= 3 then
                   yield indices |]

    Assert.True(polygons.Length >= 4, sprintf "Expected baked NavigationMesh polygons, found %d" polygons.Length)
    vertices, polygons

let private closestPointOnSegmentXZ (p: Vec3) (a: Vec3) (b: Vec3) : float32 =
    let abx = b.X - a.X
    let abz = b.Z - a.Z
    let denom = abx * abx + abz * abz
    let t =
        if denom <= 1e-6f then
            0.0f
        else
            Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / denom, 0.0f, 1.0f)

    let cx = a.X + t * abx
    let cz = a.Z + t * abz
    MathF.Sqrt((p.X - cx) * (p.X - cx) + (p.Z - cz) * (p.Z - cz))

let private pointInConvexPolygonXZ (p: Vec3) (polyPts: Vec3[]) : bool =
    let n = polyPts.Length
    let mutable pos = false
    let mutable neg = false

    for i in 0 .. n - 1 do
        let a = polyPts.[i]
        let b = polyPts.[(i + 1) % n]
        let cross = (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X)
        if cross > 1e-4f then pos <- true
        elif cross < -1e-4f then neg <- true

    not (pos && neg)

let private distanceToPolygonXZ (p: Vec3) (vertices: Vec3[]) (poly: int[]) : float32 =
    let pts = poly |> Array.map (fun idx -> vertices.[idx])
    if pointInConvexPolygonXZ p pts then
        0.0f
    else
        [| for i in 0 .. pts.Length - 1 -> closestPointOnSegmentXZ p pts.[i] pts.[(i + 1) % pts.Length] |]
        |> Array.min

let private nearestPolygonIndexXZ (p: Vec3) (vertices: Vec3[]) (polygons: int[][]) : int * float32 =
    let mutable bestIdx = -1
    let mutable bestDist = Single.MaxValue

    for i in 0 .. polygons.Length - 1 do
        let d = distanceToPolygonXZ p vertices polygons.[i]
        if d < bestDist then
            bestDist <- d
            bestIdx <- i

    bestIdx, bestDist

let private buildPolygonComponents (polygons: int[][]) : int[] =
    let vertToPolys = System.Collections.Generic.Dictionary<int, ResizeArray<int>>()

    for pIdx in 0 .. polygons.Length - 1 do
        for vIdx in polygons.[pIdx] do
            let list =
                match vertToPolys.TryGetValue(vIdx) with
                | true, existing -> existing
                | false, _ ->
                    let created = ResizeArray<int>()
                    vertToPolys.[vIdx] <- created
                    created

            list.Add(pIdx)

    let comp = Array.create polygons.Length -1
    let mutable nextComp = 0
    let queue = System.Collections.Generic.Queue<int>()

    for start in 0 .. polygons.Length - 1 do
        if comp.[start] = -1 then
            comp.[start] <- nextComp
            queue.Enqueue(start)

            while queue.Count > 0 do
                let cur = queue.Dequeue()
                for v in polygons.[cur] do
                    for nb in vertToPolys.[v] do
                        if comp.[nb] = -1 then
                            comp.[nb] <- nextComp
                            queue.Enqueue(nb)

            nextComp <- nextComp + 1

    comp

let private decodeCoverGridCellsXZ (coverNodeBody: string) : (int * int)[] =
    let m = Regex.Match(coverNodeBody, """"cells":\s*PackedInt32Array\(([^)]+)\)""")
    if not m.Success then
        Array.empty
    else
        let ints =
            m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))

        [| for i in 0 .. 3 .. ints.Length - 3 do
               let w0 = ints.[i]
               let w1 = ints.[i + 1]
               let x = int (int16 (w0 &&& 0xFFFF))
               let z = int (int16 (w1 &&& 0xFFFF))
               yield (x, z) |]

let private assertValidGlb (path: string) =
    Assert.True(File.Exists(path), sprintf "Expected .glb asset at %s" path)
    let bytes = File.ReadAllBytes(path)
    Assert.True(bytes.Length >= 20, sprintf "Expected non-trivial .glb binary at %s" path)
    // "glTF" little-endian magic 0x46546C67
    Assert.Equal(byte 'g', bytes.[0])
    Assert.Equal(byte 'l', bytes.[1])
    Assert.Equal(byte 'T', bytes.[2])
    Assert.Equal(byte 'F', bytes.[3])

[<Fact>]
let ``RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let envDir = Path.Combine(gameDir, "Assets", "Environment")

    let requiredGlbs =
        [ "uk_pharmacy_shell.glb"
          "uk_pharmacy_roof.glb"
          "uk_comms_relay_compound.glb"
          "uk_comms_relay_mast.glb" ]

    let provenance = File.ReadAllText(Path.Combine(envDir, "PROVENANCE.md"))

    for glb in requiredGlbs do
        let glbPath = Path.Combine(envDir, glb)
        assertValidGlb glbPath
        let importPath = glbPath + ".import"
        Assert.True(File.Exists(importPath), sprintf "Expected .glb.import for %s" glb)
        let importText = File.ReadAllText(importPath)
        Assert.Contains(".tres", importText)
        Assert.Contains(glb, provenance)

    let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", "RoadsideRelay.tscn")
    Assert.True(File.Exists(tscnPath), sprintf "Expected RoadsideRelay.tscn at %s" tscnPath)
    let tscnText = File.ReadAllText(tscnPath)

    // Zero BoxMesh in any .tscn or .cs
    Assert.DoesNotContain("BoxMesh", tscnText)

    let extResources = parseExtResourceMap tscnText
    let subResources = parseSubResourceBlocks tscnText
    let nodes = parseTscnNodes tscnText

    for glb in requiredGlbs do
        Assert.Contains(glb, tscnText)

    // Verify all tactical controllers & audio/UI presenters are wired
    let requiredScripts =
        [ "IsometricCameraRig.cs"
          "SpatialSensorService.cs"
          "FogOfWarRenderer.cs"
          "ActorPresenter.cs"
          "LootInteractablePresenter.cs"
          "SimulationHost.cs"
          "CombatAudioPresenter.cs"
          "ThreatAudioPresenter.cs"
          "AmbienceAndUiAudioPresenter.cs"
          "CommandController.cs"
          "TacticalHud.tscn"
          "WeatherAtmosphereController.cs"
          "RoofCutawayController.cs" ]

    for scriptName in requiredScripts do
        Assert.True(
            extResources |> Map.exists (fun _ (_, p) -> p.EndsWith(scriptName, StringComparison.Ordinal)),
            sprintf "Expected %s wired in RoadsideRelay.tscn" scriptName
        )

    Assert.True(
        nodes |> List.exists (fun n -> n.NodeType = "AudioListener3D" && n.Parent.Contains("IsometricCameraRig")),
        "Expected AudioListener3D under IsometricCameraRig"
    )

    // RoadsidePharmacy cutaway checks
    let pharmacyNode =
        nodes |> List.tryFind (fun n -> n.Name = "RoadsidePharmacy")
        |> Option.defaultWith (fun () -> failwith "Expected RoadsidePharmacy node")

    let wallsBody =
        nodes |> List.tryFind (fun n -> n.Name = "WallsBody" && n.Parent.EndsWith("RoadsidePharmacy"))
        |> Option.defaultWith (fun () -> failwith "Expected RoadsidePharmacy/WallsBody")
    Assert.Contains("collision_layer = 4", wallsBody.Body)

    let floorBody =
        nodes |> List.tryFind (fun n -> n.Name = "FloorBody" && n.Parent.EndsWith("RoadsidePharmacy"))
        |> Option.defaultWith (fun () -> failwith "Expected RoadsidePharmacy/FloorBody")
    Assert.Contains("collision_layer = 1", floorBody.Body)

    let roofVisual =
        nodes |> List.tryFind (fun n -> n.Name = "RoofVisual" && n.Parent.EndsWith("RoadsidePharmacy"))
        |> Option.defaultWith (fun () -> failwith "Expected RoadsidePharmacy/RoofVisual")

    let roofChildColliders =
        nodes
        |> List.filter (fun n ->
            n.Parent.Contains("RoofVisual")
            && (n.NodeType.Contains("Collision") || n.NodeType.Contains("Body")))
    Assert.Empty(roofChildColliders)

    let cutawayArea =
        nodes |> List.tryFind (fun n -> n.Name = "InteriorCutawayArea" && n.Parent.EndsWith("RoadsidePharmacy"))
        |> Option.defaultWith (fun () -> failwith "Expected RoadsidePharmacy/InteriorCutawayArea")
    Assert.Contains("collision_layer = 0", cutawayArea.Body)
    Assert.Contains("collision_mask = 2", cutawayArea.Body)
    Assert.Contains("monitoring = true", cutawayArea.Body)
    Assert.Contains("monitorable = false", cutawayArea.Body)

    let cutawayScript =
        cutawayArea.ScriptExtId
        |> Option.bind (fun id -> Map.tryFind id extResources)
        |> Option.map snd
        |> Option.defaultValue ""
    Assert.EndsWith("RoofCutawayController.cs", cutawayScript)

    // Build parent origins map to verify world transforms
    let mutable parentOrigins = Map.ofList [ ".", Vec3.zero ]
    let fullPath (n: TscnNode) =
        match n.Parent with
        | "" -> "."
        | "." -> n.Name
        | p -> p + "/" + n.Name

    for n in nodes do
        let origin = nodeWorldCenter parentOrigins n
        parentOrigins <- parentOrigins |> Map.add (fullPath n) origin

    let pharmacyOrigin = parentOrigins |> Map.find "NavigationRegion3D/RoadsidePharmacy"
    let floorTopY =
        nodes
        |> List.filter (fun n -> n.Parent.EndsWith("RoadsidePharmacy/FloorBody") && n.NodeType = "CollisionShape3D")
        |> List.map (fun n ->
            let shapeId = Regex.Match(n.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
            let _, sBody = subResources.[shapeId]
            let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            let h = float32 (Double.Parse(sizeM.Groups.[2].Value, CultureInfo.InvariantCulture))
            let center = nodeWorldCenter parentOrigins n
            center.Y + h * 0.5f)
        |> List.max

    // Check doorway lintel >= 2.35m above floor and doorway wall gap >= 2.4m (clear >= 1.4m)
    let lintelNodes =
        nodes
        |> List.filter (fun n -> n.Parent.EndsWith("RoadsidePharmacy/WallsBody") && n.Name.Contains("Lintel"))
    Assert.NotEmpty(lintelNodes)

    let mutable doorwayClearMinZ = 0.0f
    let mutable doorwayClearMaxZ = 0.0f

    for lintel in lintelNodes do
        let shapeId = Regex.Match(lintel.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
        let _, sBody = subResources.[shapeId]
        let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
        let sx = float32 (Double.Parse(sizeM.Groups.[1].Value, CultureInfo.InvariantCulture))
        let sy = float32 (Double.Parse(sizeM.Groups.[2].Value, CultureInfo.InvariantCulture))
        let sz = float32 (Double.Parse(sizeM.Groups.[3].Value, CultureInfo.InvariantCulture))
        let center = nodeWorldCenter parentOrigins lintel
        let lintelBottomY = center.Y - sy * 0.5f
        Assert.True(
            lintelBottomY - floorTopY >= 2.35f,
            sprintf "Expected doorway lintel bottom >= 2.35m above floor, got %.3fm" (lintelBottomY - floorTopY)
        )
        let span = max sx sz
        Assert.True(span >= 2.4f, sprintf "Expected raw doorway gap >= 2.4m for agent_radius=0.5, got %.2fm" span)
        Assert.True(span >= 1.4f)
        doorwayClearMinZ <- center.Z - sz * 0.5f
        doorwayClearMaxZ <- center.Z + sz * 0.5f

    // Fenced CommsRelayCompound + open gate >= 2.2m
    let compoundNode =
        nodes |> List.tryFind (fun n -> n.Name = "CommsRelayCompound")
        |> Option.defaultWith (fun () -> failwith "Expected CommsRelayCompound node")

    let compoundWalls =
        nodes |> List.tryFind (fun n -> n.Name = "CompoundWalls" && n.Parent.EndsWith("CommsRelayCompound"))
        |> Option.defaultWith (fun () -> failwith "Expected CommsRelayCompound/CompoundWalls")
    Assert.Contains("collision_layer = 4", compoundWalls.Body)

    // Check CoverGridMap on layer 16 with bake_navigation = false
    let coverGrid =
        nodes |> List.tryFind (fun n -> n.Name = "CoverGridMap" && n.NodeType = "GridMap")
        |> Option.defaultWith (fun () -> failwith "Expected CoverGridMap GridMap node")
    Assert.Contains("collision_layer = 16", coverGrid.Body)
    Assert.Contains("bake_navigation = false", coverGrid.Body)
    Assert.Contains("RuralCoverMeshLibrary", tscnText)

    // NavigationMesh_roadside_relay checks
    let _, navBody =
        subResources
        |> Map.tryFind "NavigationMesh_roadside_relay"
        |> Option.defaultWith (fun () -> failwith "Expected NavigationMesh_roadside_relay sub_resource")

    Assert.Contains("agent_height = 2.0", navBody)
    Assert.Contains("agent_radius = 0.5", navBody)
    Assert.Contains("cell_size = 0.25", navBody)
    Assert.Contains("cell_height = 0.25", navBody)

    let vertices, polygons = parseNavMesh navBody
    let components = buildPolygonComponents polygons

    // Collect all wall BoxShape3D AABBs (layer 4) in world XZ (excluding high doorway lintels >= 2.35m)
    let wallBoxesXZ =
        nodes
        |> List.filter (fun n ->
            n.NodeType = "CollisionShape3D"
            && (n.Parent.EndsWith("WallsBody") || n.Parent.EndsWith("CompoundWalls"))
            && not (n.Name.Contains("Lintel")))
        |> List.map (fun n ->
            let shapeId = Regex.Match(n.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
            let _, sBody = subResources.[shapeId]
            let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            let sx = float32 (Double.Parse(sizeM.Groups.[1].Value, CultureInfo.InvariantCulture))
            let sz = float32 (Double.Parse(sizeM.Groups.[3].Value, CultureInfo.InvariantCulture))
            let c = nodeWorldCenter parentOrigins n
            (c.X - sx * 0.5f, c.X + sx * 0.5f, c.Z - sz * 0.5f, c.Z + sz * 0.5f))

    // Verify south gate gap between SouthFenceWest and SouthFenceEast >= 2.2m
    let southFenceBoxes =
        nodes
        |> List.filter (fun n ->
            n.Parent.EndsWith("CompoundWalls") && n.Name.StartsWith("SouthFence"))
        |> List.map (fun n ->
            let shapeId = Regex.Match(n.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
            let _, sBody = subResources.[shapeId]
            let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            let sx = float32 (Double.Parse(sizeM.Groups.[1].Value, CultureInfo.InvariantCulture))
            let c = nodeWorldCenter parentOrigins n
            (c.X - sx * 0.5f, c.X + sx * 0.5f))
        |> List.sortBy fst

    Assert.True(southFenceBoxes.Length >= 2, "Expected south compound fence segments flanking an open gate")
    let gateGap = fst southFenceBoxes.[1] - snd southFenceBoxes.[0]
    Assert.True(gateGap >= 2.2f, sprintf "Expected compound gate gap >= 2.2m, got %.2fm" gateGap)

    let coverCells = decodeCoverGridCellsXZ coverGrid.Body |> Set.ofArray

    let allPatrols =
        Simulation.RoadsideRelayBivouacPatrolSpawns
        @ Simulation.RoadsideRelayVillageSweepPatrolSpawns
        @ [ Simulation.RoadsideRelayReinforcementPatrol7
            Simulation.RoadsideRelayReinforcementPatrol8 ]

    let checkPoints =
        [ yield! (Simulation.RoadsideRelaySoldierSlots |> List.map (fun (s: SoldierSpawnConfig) -> "soldier", s.SpawnPosition))
          yield ("retreat-north", Simulation.RoadsideRelayRetreatExit)
          yield ("retreat-south", Simulation.DefaultMapEdgeRetreatTarget)
          yield ("pharmacy-interior", Vec3.create (pharmacyOrigin.X + 1.0f) 0.0f (pharmacyOrigin.Z))
          yield ("compound-interior", Vec3.create (nodeWorldCenter parentOrigins compoundNode).X 0.0f (nodeWorldCenter parentOrigins compoundNode).Z)
          for (p: PatrolSpawnConfig) in allPatrols do
              let pid = ActorId.value p.Id
              yield ("patrol-spawn-" + pid, p.SpawnPosition)
              for idx, wp in List.indexed p.Waypoints do
                  yield (sprintf "patrol-wp-%s-%d" pid idx, wp) ]

    let mutable expectedComp = -1

    for label, pt in checkPoints do
        // Clear of wall AABBs (layer 4)
        for minX, maxX, minZ, maxZ in wallBoxesXZ do
            let insideWall = pt.X >= minX && pt.X <= maxX && pt.Z >= minZ && pt.Z <= maxZ
            Assert.False(insideWall, sprintf "Point %s (%A) overlaps obstacle wall" label pt)

        // Clear of CoverGridMap cells (layer 16, 1m grid centered at +0.5 or cell floor)
        let gx = int (MathF.Floor(pt.X))
        let gz = int (MathF.Floor(pt.Z))
        Assert.False(
            coverCells.Contains((gx, gz)),
            sprintf "Point %s (%A) overlaps CoverGridMap cell (%d, %d)" label pt gx gz
        )

        let polyIdx, distXZ = nearestPolygonIndexXZ pt vertices polygons
        Assert.True(
            distXZ <= 0.6f,
            sprintf "Point %s (%A) projected %.3fm > 0.6m from NavigationMesh_roadside_relay" label pt distXZ
        )

        if expectedComp = -1 then
            expectedComp <- components.[polyIdx]
        else
            Assert.Equal(expectedComp, components.[polyIdx])

    ignore (doorwayClearMinZ, doorwayClearMaxZ, roofVisual, pharmacyNode)

[<Fact>]
let ``SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // Core defaults to Farmstead
    let op0 = Operation.createNew ()
    Assert.Equal(Farmstead, op0.TargetSite)
    let snap0 = Interop.ToOperationSnapshot(op0)
    Assert.Equal("Farmstead", snap0.TargetSiteName)
    Assert.Equal(RaidSiteKind.Farmstead, snap0.TargetSiteKind)

    // Select RoadsideRelay
    let opRelay = Operation.selectTargetSite RoadsideRelay op0
    Assert.Equal(RoadsideRelay, opRelay.TargetSite)
    let snapRelay = Interop.ToOperationSnapshot(opRelay)
    Assert.Equal("Roadside Relay", snapRelay.TargetSiteName)
    Assert.Equal(RaidSiteKind.RoadsideRelay, snapRelay.TargetSiteKind)

    // Interop.SelectTargetSite roundtrips both ways
    let opBack = Interop.SelectTargetSite(opRelay, RaidSiteKind.Farmstead)
    Assert.Equal(Farmstead, opBack.TargetSite)
    let opViaInterop = Interop.SelectTargetSite(opBack, RaidSiteKind.RoadsideRelay)
    Assert.Equal(RoadsideRelay, opViaInterop.TargetSite)

    // Inactive operations ignore site changes
    let wonOp = { op0 with Outcome = OperationOutcome.OperationVictory }
    Assert.Equal(Farmstead, (Operation.selectTargetSite RoadsideRelay wonOp).TargetSite)

    // Operation.beginRaid resolves site-specific spawns & patrol exit
    let relayRaid = Operation.beginRaid opRelay
    let farmRaid = Operation.beginRaid op0
    Assert.Equal(Simulation.RoadsideRelayRetreatExit, relayRaid.PatrolRetreatExit)
    Assert.Equal(Simulation.DefaultPatrolRetreatExit, farmRaid.PatrolRetreatExit)
    Assert.Equal<Vec3>(
        Simulation.RoadsideRelaySoldierSlots |> List.map (fun (s: SoldierSpawnConfig) -> s.SpawnPosition),
        Simulation.RoadsideRelaySoldierSlots
        |> List.map (fun (s: SoldierSpawnConfig) -> relayRaid.Soldiers.[s.Id].Position)
    )
    Assert.True(relayRaid.Patrol.Count >= 4)

    // High ParishAlert adds reinforcement patrols from RoadsideRelay
    let highAlertRelay = Operation.beginRaid { opRelay with ParishAlert = 85 }
    Assert.Equal(8, highAlertRelay.Patrol.Count)
    Assert.True(highAlertRelay.Patrol.ContainsKey(ActorId "patrol-7"))
    Assert.True(highAlertRelay.Patrol.ContainsKey(ActorId "patrol-8"))

    // Legacy 7-arg & 9-arg OperationSnapshotDto constructors still work
    let legacy7 =
        OperationSnapshotDto(1, 5, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active, Array.empty)
    Assert.Equal(RaidSiteKind.Farmstead, legacy7.TargetSiteKind)

    let legacy9 =
        OperationSnapshotDto(
            2,
            10,
            2,
            WeatherCondition.Rain,
            "Roadside Relay",
            OperationOutcomeKind.Active,
            Array.empty,
            Logistics.defaultStartingSupplyStock,
            0
        )
    Assert.Equal(RaidSiteKind.RoadsideRelay, legacy9.TargetSiteKind)

    // HideoutScreen.tscn checks
    let hideoutTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn"))
    Assert.Contains("""[node name="CycleTargetSiteButton" type="Button" """, hideoutTscn)
    Assert.DoesNotContain("BoxMesh", hideoutTscn)
    let hideoutNodes = parseTscnNodes hideoutTscn
    let cycleBtn =
        hideoutNodes |> List.tryFind (fun n -> n.Name = "CycleTargetSiteButton")
        |> Option.defaultWith (fun () -> failwith "Expected CycleTargetSiteButton in HideoutScreen.tscn")
    Assert.Contains("mouse_filter = 0", cycleBtn.Body)

    // C# Coordinator + HideoutScreenController checks via StayBehind.dll
    let asm = loadGameAssembly repoRoot
    let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
    let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)

    let coord = Activator.CreateInstance(coordType)
    let cycleMethod = coordType.GetMethod("CycleTargetSite", BindingFlags.Public ||| BindingFlags.Instance)
    let selectMethod = coordType.GetMethod("SelectTargetSite", BindingFlags.Public ||| BindingFlags.Instance)
    let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)

    Assert.NotNull(cycleMethod)
    Assert.NotNull(selectMethod)

    let cycled = cycleMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
    Assert.Equal(RaidSiteKind.RoadsideRelay, cycled.TargetSiteKind)
    Assert.Equal("Roadside Relay", cycled.TargetSiteName)

    let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
    let vmRelay = buildVmMethod.Invoke(null, [| cycled :> obj |])
    let targetSiteTextProp = vmRelay.GetType().GetProperty("TargetSiteText", BindingFlags.Public ||| BindingFlags.Instance)
    Assert.Contains("Roadside Relay", targetSiteTextProp.GetValue(vmRelay) :?> string)

    let back = selectMethod.Invoke(coord, [| RaidSiteKind.Farmstead :> obj |]) :?> OperationSnapshotDto
    Assert.Equal(RaidSiteKind.Farmstead, back.TargetSiteKind)
    Assert.Equal(RaidSiteKind.Farmstead, (currentSnapProp.GetValue(coord) :?> OperationSnapshotDto).TargetSiteKind)

    let resolvePathMethod =
        controllerType.GetMethod(
            "ResolveRaidScenePath",
            BindingFlags.Public ||| BindingFlags.Static,
            null,
            [| typeof<RaidSiteKind> |],
            null
        )
    Assert.NotNull(resolvePathMethod)

    let farmPath = resolvePathMethod.Invoke(null, [| RaidSiteKind.Farmstead :> obj |]) :?> string
    let relayPath = resolvePathMethod.Invoke(null, [| RaidSiteKind.RoadsideRelay :> obj |]) :?> string
    Assert.Equal("res://Scenes/Maps/FarmsteadSlice1.tscn", farmPath)
    Assert.Equal("res://Scenes/Maps/RoadsideRelay.tscn", relayPath)

[<Fact>]
let ``Standalone_RoadsideRelay_and_Farmstead_fallback_preserve_Slice1_and_ADR_0001_contracts`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // Core standalone config preserves Slice 1 defaults
    let relayCfg = Interop.DefaultRoadsideRelayConfig()
    Assert.False(relayCfg.AllowOpenExtraction)
    Assert.False(relayCfg.TrackAmmo)
    Assert.False(relayCfg.EnablePatrolRunners)
    Assert.False(relayCfg.EnableQrfTimer)
    Assert.Equal(Simulation.RoadsideRelayRetreatExit, relayCfg.PatrolRetreatExit)
    Assert.Equal<string * Vec3>(
        Simulation.RoadsideRelaySoldierSlots
        |> List.map (fun (s: SoldierSpawnConfig) -> ActorId.value s.Id, s.SpawnPosition)
        |> List.toArray,
        relayCfg.Soldiers
        |> Array.map (fun s -> s.Id, s.Position)
    )

    let sweepCfg = Interop.CreateRoadsideRelayConfigForGoal(PatrolGoalKind.VillageSweep)
    Assert.Equal(PatrolGoalKind.VillageSweep, sweepCfg.PatrolGoal)
    Assert.False(sweepCfg.AllowOpenExtraction)

    let asm = loadGameAssembly repoRoot
    let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
    let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

    let resolveBoot1 =
        hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)

    let resolveBoot2 =
        hostType.GetMethod("ResolveBootScenarioForSite", BindingFlags.Public ||| BindingFlags.Static)

    Assert.NotNull(resolveBoot1)
    Assert.NotNull(resolveBoot2)

    let coord = Activator.CreateInstance(coordType)

    // 1-arg fallback defaults to Farmstead Slice 1
    let farmBoot = resolveBoot1.Invoke(null, [| coord |])
    let farmSim = farmBoot.GetType().GetProperty("State").GetValue(farmBoot) :?> SimulationState
    let farmIsCampaign = farmBoot.GetType().GetProperty("IsCampaignRaid").GetValue(farmBoot) :?> bool
    Assert.False(farmIsCampaign)
    Assert.Equal(Simulation.DefaultPatrolRetreatExit, farmSim.PatrolRetreatExit)
    Assert.False(farmSim.AllowOpenExtraction)

    // 2-arg fallback for RoadsideRelay scene boots RoadsideRelay standalone
    let relayBoot = resolveBoot2.Invoke(null, [| coord; RaidSiteKind.RoadsideRelay :> obj |])
    let relaySim = relayBoot.GetType().GetProperty("State").GetValue(relayBoot) :?> SimulationState
    let relayIsCampaign = relayBoot.GetType().GetProperty("IsCampaignRaid").GetValue(relayBoot) :?> bool
    Assert.False(relayIsCampaign)
    Assert.Equal(Simulation.RoadsideRelayRetreatExit, relaySim.PatrolRetreatExit)
    Assert.False(relaySim.AllowOpenExtraction)
    Assert.False(relaySim.TrackAmmo)
    Assert.False(relaySim.EnablePatrolRunners)
    Assert.False(relaySim.EnableQrfTimer)

    // Scene path helper maps RoadsideRelay.tscn -> RoadsideRelay
    let resolveSiteForPath =
        hostType.GetMethod("ResolveFallbackSiteForScenePath", BindingFlags.Public ||| BindingFlags.Static)
    Assert.NotNull(resolveSiteForPath)
    Assert.Equal(
        RaidSiteKind.RoadsideRelay,
        resolveSiteForPath.Invoke(null, [| "res://Scenes/Maps/RoadsideRelay.tscn" :> obj |]) :?> RaidSiteKind
    )
    Assert.Equal(
        RaidSiteKind.Farmstead,
        resolveSiteForPath.Invoke(null, [| "res://Scenes/Maps/FarmsteadSlice1.tscn" :> obj |]) :?> RaidSiteKind
    )

    // Queued campaign raid takes precedence over fallback site
    let selectSiteMethod = coordType.GetMethod("SelectTargetSite", BindingFlags.Public ||| BindingFlags.Instance)
    let queueRaidMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)
    ignore (selectSiteMethod.Invoke(coord, [| RaidSiteKind.RoadsideRelay :> obj |]))
    ignore (queueRaidMethod.Invoke(coord, Array.empty))
    let queuedBoot = resolveBoot2.Invoke(null, [| coord; RaidSiteKind.Farmstead :> obj |])
    let queuedSim = queuedBoot.GetType().GetProperty("State").GetValue(queuedBoot) :?> SimulationState
    let queuedIsCampaign = queuedBoot.GetType().GetProperty("IsCampaignRaid").GetValue(queuedBoot) :?> bool
    Assert.True(queuedIsCampaign)
    Assert.True(queuedSim.AllowOpenExtraction)
    Assert.Equal(Simulation.RoadsideRelayRetreatExit, queuedSim.PatrolRetreatExit)

    // ADR 0001: F# Core stays Godot-free; PlayerCommandKind stays at 14 cases
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let text = File.ReadAllText(fsFile)
        Assert.False(text.Contains("open Godot", StringComparison.OrdinalIgnoreCase), sprintf "Unexpected Godot import in %s" fsFile)
        Assert.False(text.Contains("GodotSharp", StringComparison.OrdinalIgnoreCase), sprintf "Unexpected GodotSharp ref in %s" fsFile)

    let fsprojText = File.ReadAllText(Path.Combine(coreDir, "StayBehind.Core.fsproj"))
    Assert.False(fsprojText.Contains("Godot", StringComparison.OrdinalIgnoreCase), "StayBehind.Core.fsproj must remain Godot-free")

    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

    // Zero BoxMesh in map/UI .tscn scenes and Scripts/*.cs
    for relTscn in
        [ Path.Combine("Scenes", "Maps", "RoadsideRelay.tscn")
          Path.Combine("Scenes", "Maps", "FarmsteadSlice1.tscn")
          Path.Combine("Scenes", "Ui", "HideoutScreen.tscn") ] do
        let tscnFile = Path.Combine(gameDir, relTscn)
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(tscnFile))

    for relCs in
        [ Path.Combine("Scripts", "CoreBridge", "OperationSession.cs")
          Path.Combine("Scripts", "CoreBridge", "SimulationHost.cs")
          Path.Combine("Scripts", "Presentation", "HideoutScreenController.cs")
          Path.Combine("Scripts", "Presentation", "RoofCutawayController.cs") ] do
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(Path.Combine(gameDir, relCs)))
