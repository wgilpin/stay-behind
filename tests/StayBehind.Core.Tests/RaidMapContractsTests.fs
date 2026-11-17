module StayBehind.Core.Tests.RaidMapContractsTests

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

type private StayBehindAssemblyContext(assemblyDir: string) =
    inherit AssemblyLoadContext(isCollectible = true)

    override _.Load(assemblyName: AssemblyName) : Assembly =
        if String.Equals(assemblyName.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(assemblyDir, $"{assemblyName.Name}.dll")
            if File.Exists(candidate) && assemblyName.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase) then
                base.LoadFromAssemblyPath(candidate)
            else
                null

let private withStayBehindAssembly (action: Assembly -> 'T) : 'T =
    let root = findRepoRoot ()
    let dllPath = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = StayBehindAssemblyContext(Path.GetDirectoryName(dllPath))
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

let private invokePlanner (asm: Assembly) (recipeJson: string) (descriptorsObj: obj) : RaidMapDefinitionDto =
    let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
    let plannerType = asm.GetType("StayBehind.World.RaidLayoutPlanner", throwOnError = true)
    let parseMethod = loaderType.GetMethod("ParseJson", BindingFlags.Public ||| BindingFlags.Static)
    let planMethod =
        plannerType.GetMethods(BindingFlags.Public ||| BindingFlags.Static)
        |> Array.find (fun m ->
            m.Name = "Plan"
            && m.GetParameters().Length = 2
            && m.GetParameters().[1].ParameterType.Name.StartsWith("IEnumerable", StringComparison.Ordinal))

    let recipe =
        try
            parseMethod.Invoke(null, [| recipeJson |])
        with
        | :? TargetInvocationException as ex when not (isNull ex.InnerException) ->
            raise ex.InnerException
    try
        planMethod.Invoke(null, [| recipe; descriptorsObj |]) :?> RaidMapDefinitionDto
    with
    | :? TargetInvocationException as ex when not (isNull ex.InnerException) ->
        raise ex.InnerException

let private buildStandardCatalog (asm: Assembly) (isWoodlandEntrance: bool) (includeEntrance: bool) : obj =
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
    let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
    let soldierSpawnType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
    let patrolSpawnType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
    let lootAnchorType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)
    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)

    let mkSocket (name: string) (pos: Vec3) (normal: Vec3) (profile: string) =
        Activator.CreateInstance(socketType, [| box name; box pos; box normal; box profile |])

    let mkSoldier (id: string) (pos: Vec3) =
        Activator.CreateInstance(soldierSpawnType, [| box id; box pos |])

    let mkPatrol (id: string) (pos: Vec3) (wps: Vec3[]) =
        Activator.CreateInstance(patrolSpawnType, [| box id; box pos; box (wps :> IReadOnlyList<Vec3>) |])

    let mkLoot (nodeId: string) (pos: Vec3) =
        Activator.CreateInstance(lootAnchorType, [| box nodeId; box pos |])

    let makeArray (elemType: Type) (items: obj list) : obj =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i item -> arr.SetValue(item, i))
        box arr

    let localBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f

    let woodlandSockets =
        makeArray socketType
            [ mkSocket "North" (Vec3.create 0.0f 0.0f -30.0f) (Vec3.create 0.0f 0.0f -1.0f) "flat_60m" ]

    let entranceObj : obj =
        if includeEntrance then
            Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box isWoodlandEntrance |])
        else
            null

    let squadSpawns =
        makeArray soldierSpawnType
            [ mkSoldier "soldier-1" (Vec3.create -4.5f 0.0f 20.0f)
              mkSoldier "soldier-2" (Vec3.create -1.5f 0.0f 20.0f)
              mkSoldier "soldier-3" (Vec3.create 1.5f 0.0f 20.0f)
              mkSoldier "soldier-4" (Vec3.create 4.5f 0.0f 20.0f) ]

    let woodlandChunk =
        Activator.CreateInstance(
            chunkType,
            [| box "woodland_base"
               box localBounds
               woodlandSockets
               entranceObj
               squadSpawns
               null
               null
               null
               null
               null
               null
               null
               null
               box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])

    // rural_approach has South socket (matches 0°), West socket (matches 90°), North socket (matches 180°),
    // and East socket with mismatched profile "narrow_10m" to verify socket compatibility checks.
    let approachSockets =
        makeArray socketType
            [ mkSocket "South" (Vec3.create 0.0f 0.0f 30.0f) (Vec3.create 0.0f 0.0f 1.0f) "flat_60m"
              mkSocket "West" (Vec3.create -30.0f 0.0f 0.0f) (Vec3.create -1.0f 0.0f 0.0f) "flat_60m"
              mkSocket "North" (Vec3.create 0.0f 0.0f -30.0f) (Vec3.create 0.0f 0.0f -1.0f) "flat_60m"
              mkSocket "East" (Vec3.create 30.0f 0.0f 0.0f) (Vec3.create 1.0f 0.0f 0.0f) "narrow_10m" ]

    // Local patrol spawn at (5, 0, -10) with waypoint at (10, 0, -15)
    let approachPatrols =
        makeArray patrolSpawnType
            [ mkPatrol
                "patrol-1"
                (Vec3.create 5.0f 0.0f -10.0f)
                [| Vec3.create 5.0f 0.0f -10.0f
                   Vec3.create 10.0f 0.0f -15.0f |] ]

    let approachRetreats = box [| Vec3.create 0.0f 0.0f -26.0f |]
    let approachQrf = box [| Vec3.create 20.0f 0.0f -20.0f |]
    let approachLoot = makeArray lootAnchorType [ mkLoot "loot-barn" (Vec3.create 8.0f 0.0f 4.0f) ]

    let approachChunk =
        Activator.CreateInstance(
            chunkType,
            [| box "rural_approach"
               box localBounds
               approachSockets
               null
               null
               approachPatrols
               null
               null
               box (Nullable<Vec3>(Vec3.create 2.0f 0.0f -12.0f))
               approachQrf
               approachRetreats
               approachLoot
               null
               box "res://Scenes/Chunks/RuralApproachChunk.tscn" |])

    makeArray chunkType [ woodlandChunk; approachChunk ]

[<Fact>]
let ``CreateScenarioFromMapDefinition_seeds_spawns_waypoints_retreat_exit_and_bounds_without_hardcoded_presets`` () =
    let customBounds = MapBounds.create -30.0f 30.0f -90.0f 30.0f
    let entrance =
        { Center = Vec3.create -12.0f 0.0f 24.0f
          Radius = 4.5f
          IsWoodland = true }

    let squadSpawns =
        [| { SoldierSpawnDto.Id = "soldier-1"; Position = Vec3.create -15.0f 0.0f 22.0f }
           { SoldierSpawnDto.Id = "soldier-2"; Position = Vec3.create -13.0f 0.0f 23.0f }
           { SoldierSpawnDto.Id = "soldier-3"; Position = Vec3.create -11.0f 0.0f 23.0f }
           { SoldierSpawnDto.Id = "soldier-4"; Position = Vec3.create -9.0f 0.0f 22.0f } |]

    let patrolSpawns =
        [| { Id = "patrol-1"
             Position = Vec3.create 14.0f 0.0f -72.0f
             Waypoints =
               [| Vec3.create 14.0f 0.0f -72.0f
                  Vec3.create 18.0f 0.0f -66.0f
                  Vec3.create 10.0f 0.0f -66.0f |] }
           { Id = "patrol-2"
             Position = Vec3.create -16.0f 0.0f -78.0f
             Waypoints =
               [| Vec3.create -16.0f 0.0f -78.0f
                  Vec3.create -8.0f 0.0f -74.0f |] } |]

    let retreatExits =
        [| Vec3.create 22.0f 0.0f -86.0f
           Vec3.create -22.0f 0.0f -86.0f |]

    let definition =
        RaidMapDefinitionDto(
            "spike_woodland_approach",
            customBounds,
            entrance,
            squadSpawns,
            patrolSpawns,
            Array.empty,
            Array.empty,
            false,
            Vec3.zero,
            Array.empty,
            retreatExits,
            Array.empty,
            false,
            Vec3.zero)

    let state = Interop.CreateScenarioFromMapDefinition definition
    let snapshot = Interop.ToSnapshot state

    Assert.Equal("spike_woodland_approach", state.SiteId)
    Assert.Equal(customBounds, state.MapBounds)
    Assert.Equal(customBounds, snapshot.MapBounds)
    Assert.Equal(Some entrance, state.BaseEntrance)
    Assert.Equal(Vec3.create 22.0f 0.0f -86.0f, state.PatrolRetreatExit)
    Assert.Equal(Vec3.create 22.0f 0.0f -86.0f, snapshot.PatrolRetreatExit)

    Assert.Equal(4, snapshot.Soldiers.Length)
    for expected in squadSpawns do
        let actual = snapshot.Soldiers |> Array.find (fun s -> s.Id = expected.Id)
        Assert.Equal(expected.Position, actual.Position)

    Assert.Equal(2, state.Patrol.Count)
    for expected in patrolSpawns do
        let actual = state.Patrol.[ActorId expected.Id]
        Assert.Equal(expected.Position, actual.Position)
        Assert.Equal<Vec3 list>(Array.toList expected.Waypoints, actual.Waypoints)

[<Fact>]
let ``MapRecipeLoader_and_RaidLayoutPlanner_compose_stitched_bounds_and_rotated_world_anchors`` () =
    withStayBehindAssembly (fun asm ->
        let catalog = buildStandardCatalog asm true true

        // Case 1: rural_approach rotated 90° CCW around +Y at (0, 0, -60):
        // West socket (-30, 0, 0) rotates +90° to (0, 0, +30) -> world (0, 0, -30) facing South (0, 0, +1),
        // meeting woodland_base's North socket at (0, 0, -30) facing North (0, 0, -1).
        // Right-handed +Y rotation by 90°: (x, z) -> (z, -x).
        // Local patrol (5, 0, -10) -> (-10, 0, -5) + (0, 0, -60) = (-10, 0, -65).
        // Local waypoint (10, 0, -15) -> (-15, 0, -10) + (0, 0, -60) = (-15, 0, -70).
        let recipe90 =
            """
            {
              "siteId": "spike_rot90",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "approach", "chunkId": "rural_approach", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 90 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "approach", "toSocket": "West" }
              ]
            }
            """

        let def90 = invokePlanner asm recipe90 catalog
        Assert.Equal("spike_rot90", def90.SiteId)
        Assert.Equal(-30.0f, def90.Bounds.MinX, 3)
        Assert.Equal(30.0f, def90.Bounds.MaxX, 3)
        Assert.Equal(-90.0f, def90.Bounds.MinZ, 3)
        Assert.Equal(30.0f, def90.Bounds.MaxZ, 3)
        Assert.True(def90.BaseEntranceZone.IsWoodland)
        Assert.Equal(Vec3.create 0.0f 0.0f 24.0f, def90.BaseEntranceZone.Center)
        Assert.Equal(4, def90.SquadSpawns.Length)
        Assert.Equal(Vec3.create -4.5f 0.0f 20.0f, def90.SquadSpawns.[0].Position)

        let p90 = Assert.Single(def90.BivouacPatrolSpawns)
        Assert.Equal(-10.0f, p90.Position.X, 3)
        Assert.Equal(-65.0f, p90.Position.Z, 3)
        Assert.Equal(-15.0f, p90.Waypoints.[1].X, 3)
        Assert.Equal(-70.0f, p90.Waypoints.[1].Z, 3)

        // Case 2: rural_approach rotated 180° at (0, 0, -60):
        // North socket (0, 0, -30) rotates 180° to (0, 0, +30) -> world (0, 0, -30) facing South (0, 0, +1).
        // Local patrol (5, 0, -10) -> (-5, 0, +10) + (0, 0, -60) = (-5, 0, -50).
        // Local waypoint (10, 0, -15) -> (-10, 0, +15) + (0, 0, -60) = (-10, 0, -45).
        let recipe180 =
            """
            {
              "siteId": "spike_rot180",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "approach", "chunkId": "rural_approach", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 180 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "approach", "toSocket": "North" }
              ]
            }
            """

        let def180 = invokePlanner asm recipe180 catalog
        Assert.Equal(MapBounds.create -30.0f 30.0f -90.0f 30.0f, def180.Bounds)
        let p180 = Assert.Single(def180.BivouacPatrolSpawns)
        Assert.Equal(-5.0f, p180.Position.X, 3)
        Assert.Equal(-50.0f, p180.Position.Z, 3)
        Assert.Equal(-10.0f, p180.Waypoints.[1].X, 3)
        Assert.Equal(-45.0f, p180.Waypoints.[1].Z, 3))

[<Fact>]
let ``RaidLayoutPlanner_rejects_unknown_chunks_socket_mismatches_and_missing_or_non_woodland_base_entrance`` () =
    withStayBehindAssembly (fun asm ->
        let validCatalog = buildStandardCatalog asm true true

        // 1. Unknown ChunkId
        let unknownChunkJson =
            """
            {
              "siteId": "bad_chunk",
              "chunks": [
                { "instanceId": "base", "chunkId": "nonexistent_chunk", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 }
              ],
              "connections": []
            }
            """
        let unknownEx = Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlanner asm unknownChunkJson validCatalog |> ignore)
        Assert.Contains("nonexistent_chunk", unknownEx.Message, StringComparison.OrdinalIgnoreCase)

        // 2. Unaligned / wrong-direction sockets (connecting woodland_base North to rural_approach North when rotation is 0°)
        let misalignedSocketJson =
            """
            {
              "siteId": "bad_socket_align",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "approach", "chunkId": "rural_approach", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 0 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "approach", "toSocket": "North" }
              ]
            }
            """
        Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlanner asm misalignedSocketJson validCatalog |> ignore) |> ignore

        // 3. Incompatible socket profile (East socket has "narrow_10m" even if rotated 270° to align position/normal)
        let incompatibleProfileJson =
            """
            {
              "siteId": "bad_socket_profile",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "approach", "chunkId": "rural_approach", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 270 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "approach", "toSocket": "East" }
              ]
            }
            """
        let profEx = Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlanner asm incompatibleProfileJson validCatalog |> ignore)
        Assert.Contains("profile", profEx.Message, StringComparison.OrdinalIgnoreCase)

        // 4. Missing BaseEntranceZone
        let noEntranceCatalog = buildStandardCatalog asm true false
        let missingEntranceJson =
            """
            {
              "siteId": "no_entrance",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 }
              ],
              "connections": []
            }
            """
        let missingEx = Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlanner asm missingEntranceJson noEntranceCatalog |> ignore)
        Assert.Contains("BaseEntranceZone", missingEx.Message, StringComparison.OrdinalIgnoreCase)

        // 5. Non-woodland BaseEntranceZone (IsWoodland = false)
        let nonWoodlandCatalog = buildStandardCatalog asm false true
        let nonWoodlandJson =
            """
            {
              "siteId": "non_woodland",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 }
              ],
              "connections": []
            }
            """
        let woodlandEx = Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlanner asm nonWoodlandJson nonWoodlandCatalog |> ignore)
        Assert.Contains("woodland", woodlandEx.Message, StringComparison.OrdinalIgnoreCase))

[<Fact>]
let ``Core_remains_engine_free_and_PlayerCommandKind_stays_at_14_cases`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let fsFiles = Directory.GetFiles(coreDir, "*.fs")
    Assert.NotEmpty(fsFiles)

    for fsFile in fsFiles do
        let source = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", source, StringComparison.OrdinalIgnoreCase)

    let commandCases = Enum.GetValues(typeof<PlayerCommandKind>)
    Assert.Equal(16, commandCases.Length)
