module StayBehind.Core.Tests.CorridorQrfVerificationTests

open System
open System.Collections.Generic
open System.Globalization
open System.IO
open System.Reflection
open System.Runtime.Loader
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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")
    let loadCtx = new StayBehindAssemblyContext(binDir)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

type private TscnNode =
    { Name: string
      NodeType: string
      Parent: string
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
          let endIdx = if i + 1 < matches.Count then matches.[i + 1].Index else tscnText.Length
          yield
              { Name = m.Groups.[1].Value
                NodeType = m.Groups.[2].Value
                Parent = m.Groups.[3].Value
                Body = tscnText.Substring(startIdx, endIdx - startIdx) } ]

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

let private tryParseVector3Field (body: string) (key: string) : Vec3 option =
    let m =
        Regex.Match(
            body,
            $@"(?m)^{Regex.Escape(key)}\s*=\s*Vector3\(\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*\)"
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

let private nodeLocalCenter (parentOrigins: Map<string, Vec3>) (node: TscnNode) : Vec3 =
    let parentPos =
        match node.Parent with
        | ""
        | "." -> Vec3.zero
        | p -> parentOrigins |> Map.tryFind p |> Option.defaultValue Vec3.zero
    let localPos = tryParseVector3Transform node.Body |> Option.defaultValue Vec3.zero
    Vec3.add parentPos localPos

let private buildParentOrigins (nodes: TscnNode list) : Map<string, Vec3> =
    let mutable parentOrigins = Map.ofList [ ".", Vec3.zero ]
    let fullPath (n: TscnNode) =
        match n.Parent with
        | "" -> "."
        | "." -> n.Name
        | p -> p + "/" + n.Name
    for n in nodes do
        let origin = nodeLocalCenter parentOrigins n
        parentOrigins <- parentOrigins |> Map.add (fullPath n) origin
    parentOrigins

let private tryGetIntProp (body: string) (key: string) : int option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*(-?\d+)\s*$")
    if m.Success then Some(Int32.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)) else None

let private tryGetStringProp (body: string) (key: string) : string option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*""([^""]*)""\s*$")
    if m.Success then Some(m.Groups.[1].Value) else None

let private extractDescriptorFromTscn (chunkId: string) (scenePath: string) (tscnText: string) (asm: Assembly) : obj =
    let nodes = parseTscnNodes tscnText
    let parentOrigins = buildParentOrigins nodes

    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
    let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
    let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
    let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
    let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)

    let mkArr (elemType: Type) (items: obj list) =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i x -> arr.SetValue(x, i))
        box arr

    let fullPath (n: TscnNode) =
        match n.Parent with
        | "" -> "."
        | "." -> n.Name
        | p -> p + "/" + n.Name

    let sockets = ResizeArray<obj>()
    let mutable baseEntrance : obj = null
    let squadSpawns = ResizeArray<obj>()
    let bivouacPatrols = ResizeArray<obj>()
    let sweepPatrols = ResizeArray<obj>()
    let reinforcementPatrols = ResizeArray<obj>()
    let mutable campfirePos : Nullable<Vec3> = Nullable()
    let qrfAnchors = ResizeArray<Vec3>()
    let retreatExits = ResizeArray<Vec3>()
    let lootAnchors = ResizeArray<obj>()
    let mutable commsRelayPos : Nullable<Vec3> = Nullable()

    for n in nodes do
        match tryGetIntProp n.Body "Kind" with
        | Some kind when kind <> 11 ->
            let pos = nodeLocalCenter parentOrigins n
            let anchorId = tryGetStringProp n.Body "AnchorId" |> Option.defaultValue n.Name
            let nodePath = fullPath n
            let collectWaypoints () : IReadOnlyList<Vec3> =
                let wps =
                    nodes
                    |> List.filter (fun c -> c.Parent = nodePath && c.NodeType = "Marker3D")
                    |> List.map (fun c -> nodeLocalCenter parentOrigins c)
                if List.isEmpty wps then [| pos |] :> IReadOnlyList<Vec3>
                else (List.toArray wps) :> IReadOnlyList<Vec3>

            match kind with
            | 0 ->
                let normal = tryParseVector3Field n.Body "OutwardNormal" |> Option.defaultValue (Vec3.create 0.0f 0.0f -1.0f)
                let profile = tryGetStringProp n.Body "SocketProfile" |> Option.defaultValue "flat_60m"
                sockets.Add(Activator.CreateInstance(socketType, [| box anchorId; box pos; box normal; box profile |]))
            | 1 ->
                let isWoodland = n.Body.Contains("IsWoodland = true")
                baseEntrance <- Activator.CreateInstance(entranceType, [| box pos; box 4.5f; box isWoodland |])
            | 2 ->
                squadSpawns.Add(Activator.CreateInstance(soldierType, [| box anchorId; box pos |]))
            | 3 ->
                bivouacPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 4 ->
                sweepPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 5 ->
                reinforcementPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 6 ->
                campfirePos <- Nullable<Vec3>(pos)
            | 7 ->
                qrfAnchors.Add(pos)
            | 8 ->
                retreatExits.Add(pos)
            | 9 ->
                lootAnchors.Add(Activator.CreateInstance(lootType, [| box anchorId; box pos |]))
            | 10 ->
                commsRelayPos <- Nullable<Vec3>(pos)
            | _ -> ()
        | _ -> ()

    let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
    Activator.CreateInstance(
        chunkType,
        [| box chunkId
           box bounds60
           mkArr socketType (Seq.toList sockets)
           baseEntrance
           mkArr soldierType (Seq.toList squadSpawns)
           mkArr patrolType (Seq.toList bivouacPatrols)
           mkArr patrolType (Seq.toList sweepPatrols)
           mkArr patrolType (Seq.toList reinforcementPatrols)
           box campfirePos
           box (qrfAnchors.ToArray())
           box (retreatExits.ToArray())
           mkArr lootType (Seq.toList lootAnchors)
           box commsRelayPos
           box scenePath |])

let private loadAllRouteDefinitions (repoRoot: string) (asm: Assembly) =
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let woodlandText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn"))
    let hedgerowText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "HedgerowLaneChunk.tscn"))
    let farmPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn"))
    let relayPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn"))

    let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
    let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)

    let descriptorsArr = Array.CreateInstance(chunkType, 4)
    descriptorsArr.SetValue(extractDescriptorFromTscn "woodland_base" "res://Scenes/Chunks/WoodlandBaseChunk.tscn" woodlandText asm, 0)
    descriptorsArr.SetValue(extractDescriptorFromTscn "hedgerow_lane" "res://Scenes/Chunks/HedgerowLaneChunk.tscn" hedgerowText asm, 1)
    descriptorsArr.SetValue(extractDescriptorFromTscn "farmstead_poi" "res://Scenes/Chunks/FarmsteadPoiChunk.tscn" farmPoiText asm, 2)
    descriptorsArr.SetValue(extractDescriptorFromTscn "roadside_relay_poi" "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" relayPoiText asm, 3)

    let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
    let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
    let farmRecipe = loadMethod.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", "farmstead_route.json")) |])
    let relayRecipe = loadMethod.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")) |])
    let farmMapDef = planMethod.Invoke(null, [| farmRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
    let relayMapDef = planMethod.Invoke(null, [| relayRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
    hedgerowText, farmMapDef, relayMapDef

[<Fact>]
let ``HedgerowLane_and_stitched_routes_provide_navmesh_valid_POI_and_corridor_QrfEntryAnchors_and_steer_spawned_waves_across_seams`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let hedgerowText, farmMapDef, relayMapDef = loadAllRouteDefinitions repoRoot asm

        // AC-1: HedgerowLaneChunk.tscn carries qrf-lane-west & qrf-lane-east (Kind = 7) and zero BoxMesh
        Assert.DoesNotContain("BoxMesh", hedgerowText)
        Assert.DoesNotContain("HeightMapShape3D", hedgerowText)
        Assert.Contains("AnchorId = \"qrf-lane-west\"", hedgerowText)
        Assert.Contains("AnchorId = \"qrf-lane-east\"", hedgerowText)

        let hedgerowNodes = parseTscnNodes hedgerowText
        let qrfNodes =
            hedgerowNodes
            |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 7)
        Assert.Equal(2, qrfNodes.Length)

        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let tryResolvePatrolNavTarget = sensorType.GetMethod("TryResolvePatrolNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(tryResolvePatrolNavTarget)

        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)

        for mapDef in [ farmMapDef; relayMapDef ] do
            // AC-1: >= 4 anchors spanning northern POI (Z < -90m) and HedgerowLane corridor (-90m < Z < -30m)
            Assert.True(mapDef.QrfEntryAnchors.Length >= 4, $"Expected >= 4 QrfEntryAnchors on {mapDef.SiteId}, got {mapDef.QrfEntryAnchors.Length}")
            let poiAnchors = mapDef.QrfEntryAnchors |> Array.filter (fun a -> a.Z < -90.0f)
            let corridorAnchors = mapDef.QrfEntryAnchors |> Array.filter (fun a -> a.Z > -90.0f && a.Z < -30.0f)
            Assert.True(poiAnchors.Length >= 2, $"Expected >= 2 POI QrfEntryAnchors (Z < -90m) on {mapDef.SiteId}")
            Assert.True(corridorAnchors.Length >= 2, $"Expected >= 2 corridor QrfEntryAnchors (-90m < Z < -30m) on {mapDef.SiteId}")

            // All anchors lie cleanly within route MapBounds
            for anchor in mapDef.QrfEntryAnchors do
                Assert.InRange(anchor.X, mapDef.Bounds.MinX + 2.0f, mapDef.Bounds.MaxX - 2.0f)
                Assert.InRange(anchor.Z, mapDef.Bounds.MinZ + 2.0f, mapDef.Bounds.MaxZ - 2.0f)

            // AC-2: Wave 1 enters northern/contact-nearest anchor; Wave 2 includes corridor flank anchor;
            // SpatialSensorService.TryResolvePatrolNavTarget + NavSteer advances patrol-qrf-* southward across Z = -90m and Z = -30m seams
            let coord = Activator.CreateInstance(coordType)
            let selectSiteById = coordType.GetMethod("SelectTargetSiteById", BindingFlags.Public ||| BindingFlags.Instance)
            selectSiteById.Invoke(coord, [| box mapDef.SiteId |]) |> ignore
            let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
            Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coord, Array.empty) :?> string)

            let boot = resolveFromDef.Invoke(null, [| coord; box RaidSiteKind.Farmstead; box mapDef |])
            let sim0 = boot.GetType().GetProperty("State").GetValue(boot) :?> SimulationState

            // Contact near POI triggers countdown -> Wave 1 spawns at northern POI anchor (Z < -90m)
            let nearZero =
                { sim0 with
                    QrfWaveState = Countdown 0.1f
                    QrfRemainingSeconds = Some 0.1f
                    Patrol =
                        sim0.Patrol
                        |> Map.change (ActorId "patrol-1") (Option.map (fun m ->
                            { m with
                                Awareness = 1.0f
                                Posture = Engaging
                                KnownThreatPosition = Some(Vec3.create 0.0f 0.0f -128.0f) })) }
            let wave1Step = Interop.Step nearZero 0.2f Array.empty (SensorSnapshotDto(Array.empty))
            Assert.Equal(MissionOutcomeKind.InProgress, wave1Step.Snapshot.Outcome)
            Assert.Equal(1, wave1Step.State.QrfWaveCount)

            let wave1SpawnEv =
                wave1Step.Events
                |> Array.find (fun e -> e.Kind = SimEventKind.QrfWaveSpawned)
            Assert.True(wave1SpawnEv.Position.Z < -90.0f, $"Expected Wave 1 on {mapDef.SiteId} to enter northern POI anchor (Z < -90m), got Z={wave1SpawnEv.Position.Z}")

            let w1Ids =
                wave1Step.State.Patrol
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.IsQrfMember && (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal) then Some id else None)
            Assert.InRange(w1Ids.Length, 3, 4)

            // Wave 2 follow-up expiry enters from a HedgerowLane corridor flank anchor (-90m < Z < -30m)
            let wave2Ready =
                { wave1Step.State with
                    QrfWaveState = WaveActive(1, 0.1f)
                    QrfRemainingSeconds = Some 0.1f }
            let wave2Step = Interop.Step wave2Ready 0.2f Array.empty (SensorSnapshotDto(Array.empty))
            Assert.Equal(2, wave2Step.State.QrfWaveCount)
            let wave2SpawnEv =
                wave2Step.Events
                |> Array.find (fun e -> e.Kind = SimEventKind.QrfWaveSpawned)
            Assert.True(
                wave2SpawnEv.Position.Z > -90.0f && wave2SpawnEv.Position.Z < -30.0f,
                $"Expected Wave 2 on {mapDef.SiteId} to enter corridor flank anchor (-90m < Z < -30m), got Z={wave2SpawnEv.Position.Z}")

            // Drive Wave 1 QRF pursuer southward from POI (Z < -90m) across Z = -90m and Z = -30m seams
            // once a corridor QRF spotter visually sights soldier-1 near WoodlandBase (Z = -10m).
            let leadQrfId = w1Ids.Head
            let spotterId =
                wave2Step.State.Patrol
                |> Map.toList
                |> List.pick (fun (id, m) ->
                    if m.IsQrfMember && (ActorId.value id).StartsWith("patrol-qrf-w2-", StringComparison.Ordinal) then Some id else None)
            let spottedSouthPos = Vec3.create 0.0f 0.0f -10.0f
            let spotSightlines =
                [| { ObserverId = ActorId.value spotterId
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 15.0f } |]
            let mutable pursueState =
                { wave2Step.State with
                    Soldiers =
                        wave2Step.State.Soldiers
                        |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 500; Position = spottedSouthPos }))
                    Patrol =
                        wave2Step.State.Patrol
                        |> Map.change spotterId (Option.map (fun m ->
                            { m with
                                Position = Vec3.create 0.0f 0.0f -25.0f
                                Facing = Vec3.create 0.0f 0.0f 1.0f })) }
            let mutable crossedNorthSeam = false
            let mutable crossedSouthSeam = false

            for _ in 1 .. 140 do
                let snap = Interop.ToSnapshot pursueState
                let qrfDto = snap.Patrol |> Array.find (fun p -> p.Id = ActorId.value leadQrfId)
                let outArgs : obj[] = [| box snap; box spotSightlines; box qrfDto; box Combat.DefaultWeaponRange; box Vec3.zero |]
                let hasTarget = tryResolvePatrolNavTarget.Invoke(null, outArgs) :?> bool
                let targetPos = outArgs.[4] :?> Vec3
                let steers =
                    if hasTarget then
                        let delta = Vec3.flattenXZ (Vec3.sub targetPos qrfDto.Position)
                        if Vec3.lengthSq delta > 1e-6f then
                            [| { ActorId = qrfDto.Id; Steer = Vec3.normalize delta } |]
                        else
                            Array.empty
                    else
                        Array.empty
                let step = Interop.Step pursueState 0.25f Array.empty (SensorSnapshotDto(steers, spotSightlines))
                pursueState <- step.State
                let updated = pursueState.Patrol.[leadQrfId]
                if updated.Position.Z > -90.0f then
                    crossedNorthSeam <- true
                if updated.Position.Z > -30.0f then
                    crossedSouthSeam <- true

            Assert.True(crossedNorthSeam, $"Expected Wave 1 QRF pursuer on {mapDef.SiteId} to cross Z = -90m seam")
            Assert.True(crossedSouthSeam, $"Expected Wave 1 QRF pursuer on {mapDef.SiteId} to cross Z = -30m seam toward WoodlandBase"))

[<Fact>]
let ``Stitched_RoadsideRelay_rigging_spawns_live_Qrf_waves_and_requires_physical_woodland_extraction`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let _, farmMapDef, relayMapDef = loadAllRouteDefinitions repoRoot asm

        let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
        for fsFile in Directory.GetFiles(coreDir, "*.fs") do
            Assert.True(File.ReadAllLines(fsFile).Length < 750, $"{Path.GetFileName(fsFile)} >= 750 lines")
            Assert.DoesNotContain("Godot", File.ReadAllText(fsFile), StringComparison.OrdinalIgnoreCase)

        Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let selectSiteById = coordType.GetMethod("SelectTargetSiteById", BindingFlags.Public ||| BindingFlags.Instance)
        let currentOpProp = coordType.GetProperty("CurrentOperation", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        let tryComplete = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)

        let formatQrf = hudType.GetMethod("FormatQrfStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let formatBannerHeader = hudType.GetMethod("FormatQrfCountdownHeaderText", BindingFlags.Public ||| BindingFlags.Static)
        let shouldShowBanner = hudType.GetMethod("ShouldShowQrfCountdownBanner", BindingFlags.Public ||| BindingFlags.Static)
        let shouldShowReturn = hudType.GetMethod("ShouldShowReturnToHideoutButton", BindingFlags.Public ||| BindingFlags.Static)

        let blindSensors = SensorSnapshotDto(Array.empty)

        // AC-3: Roadside Relay campaign raid with DemolitionParts + RelayCodes -> rig relay-comms -> QRF = 00:00 spawns Wave 1 -> physical extraction at Z = +24 -> OperationVictory
        let stagedOp =
            { Operation.createNewWithSeed 7777u with
                Supplies =
                    { Logistics.defaultStartingSupplyStock with
                        DemolitionParts = 1
                        RelayCodes = 1 } }
        let coordRelay = Activator.CreateInstance(coordType, [| box stagedOp |])
        selectSiteById.Invoke(coordRelay, [| box SiteManifest.RoadsideRelayId |]) |> ignore
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coordRelay, Array.empty) :?> string)

        let bootRelay = resolveFromDef.Invoke(null, [| coordRelay; box RaidSiteKind.RoadsideRelay; box relayMapDef |])
        let relayState0 = bootRelay.GetType().GetProperty("State").GetValue(bootRelay) :?> SimulationState
        let relayPos = relayState0.LootNodes.[Logistics.CommsRelayNodeId].Position

        // Scene authoring adds the relay mast fixture in epic 05; inject it so soldier-1's delay-fuzed PE8 can arm it.
        let mast =
            Sabotage.createInitialFixture
                (NodeId Sabotage.RelayMastPe8FixtureId)
                TacticalFixtureKind.ExteriorPe8Target
                (Vec3.create (relayPos.X + 1.0f) 0.0f relayPos.Z)
                "Relay Mast"
        let atRelay =
            { relayState0 with
                TacticalFixtures = Map.add mast.Id mast relayState0.TacticalFixtures
                Soldiers =
                    relayState0.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = relayPos; Loadout = { s.Loadout with DelayPe8Charges = 1 } })) }
        let cur = (Interop.Step atRelay 0.1f [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", mast.Position) |] blindSensors).State

        // Arming is silent: relay sabotaged, no QRF countdown until a loud event
        Assert.True(cur.IsRelayRigged)
        Assert.Equal(MissionOutcomeKind.InProgress, (Interop.ToSnapshot cur).Outcome)
        Assert.True(cur.QrfRemainingSeconds.IsNone)

        // Advance past QRF = 00:00 -> Wave 1 deploys without teleport-scatter
        let nearZero =
            { cur with
                QrfWaveState = Countdown 0.1f
                QrfRemainingSeconds = Some 0.1f }
        let wave1Res = Interop.Step nearZero 0.25f Array.empty blindSensors
        Assert.Equal(MissionOutcomeKind.InProgress, wave1Res.Snapshot.Outcome)
        Assert.Empty(wave1Res.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))
        Assert.True(wave1Res.Snapshot.IsQrfWaveActive)
        Assert.Equal(1, wave1Res.Snapshot.QrfWaveCount)
        Assert.True(
            wave1Res.Snapshot.Patrol |> Array.exists (fun p -> p.Id.StartsWith("patrol-qrf-w1-", StringComparison.Ordinal) && p.IsQrfMember),
            "Expected spawned Wave 1 patrol-qrf-w1-* PatrolActors")

        Assert.True((formatQrf.Invoke(null, [| box wave1Res.Snapshot |]) :?> string).StartsWith("QRF: WAVE 1 [NEXT ", StringComparison.Ordinal))
        Assert.Equal("QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!", formatBannerHeader.Invoke(null, [| box wave1Res.Snapshot |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box wave1Res.Snapshot |]) :?> bool)

        // ExtractSquad while north of BaseEntranceZone must NOT extract (physical woodland extraction required)
        let northExtractAttempt =
            Interop.Step wave1Res.State 0.2f [| PlayerCommandDto.ExtractSquad() |] blindSensors
        Assert.Equal(MissionOutcomeKind.InProgress, northExtractAttempt.Snapshot.Outcome)

        // Withdraw all living squadmates to BaseEntranceZone (Z = +24) and extract -> OperationVictory
        let zoneCenter = relayMapDef.BaseEntranceZone.Center
        let atWoodland =
            { northExtractAttempt.State with
                Soldiers =
                    northExtractAttempt.State.Soldiers
                    |> Map.map (fun _ s -> { s with Position = zoneCenter }) }
        let extracted = Interop.Step atWoodland 0.2f [| PlayerCommandDto.ExtractSquad() |] blindSensors
        Assert.Equal(MissionOutcomeKind.Victory, extracted.Snapshot.Outcome)
        Assert.True(shouldShowReturn.Invoke(null, [| box true; box extracted.Snapshot.Outcome |]) :?> bool)
        Assert.True(tryComplete.Invoke(null, [| coordRelay; extracted.State; box true |]) :?> bool)
        let opFinal = currentOpProp.GetValue(coordRelay) :?> OperationState
        Assert.Equal(OperationOutcome.OperationVictory, opFinal.Outcome)

        // AC-3 (Farmstead branch): Day advances with wave ParishAlert (+5) and BaseExposureSummary HideoutCompromise applied
        let opFarmStart = Operation.createNewWithSeed 8888u
        let coordFarm = Activator.CreateInstance(coordType, [| box opFarmStart |])
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coordFarm, Array.empty) :?> string)
        let bootFarm = resolveFromDef.Invoke(null, [| coordFarm; box RaidSiteKind.Farmstead; box farmMapDef |])
        let farmState0 = bootFarm.GetType().GetProperty("State").GetValue(bootFarm) :?> SimulationState
        let farmWaveReady =
            { farmState0 with
                QrfWaveState = Countdown 0.1f
                QrfRemainingSeconds = Some 0.1f }
        let farmWave1 = Interop.Step farmWaveReady 0.25f Array.empty blindSensors
        Assert.Equal(1, farmWave1.State.QrfWaveCount)

        let farmQrfId =
            farmWave1.State.Patrol
            |> Map.toList
            |> List.find (fun (_, m) -> m.IsQrfMember)
            |> fst
        let farmExposed =
            { farmWave1.State with
                Soldiers = farmWave1.State.Soldiers |> Map.map (fun _ s -> { s with Position = farmMapDef.BaseEntranceZone.Center })
                Patrol =
                    farmWave1.State.Patrol
                    |> Map.change farmQrfId (Option.map (fun m -> { m with Position = Vec3.create 0.0f 0.0f 10.0f })) }
        let exposedSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = ActorId.value farmQrfId; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 14.0f } |],
                Array.empty)
        let farmExtracted = Interop.Step farmExposed 0.25f [| PlayerCommandDto.ExtractSquad() |] exposedSensors
        Assert.Equal(MissionOutcomeKind.Victory, farmExtracted.Snapshot.Outcome)
        Assert.True(farmExtracted.Snapshot.HasBaseExposure)
        Assert.True(farmExtracted.Snapshot.BaseExposure.CompromiseDelta > 0)
        Assert.True(tryComplete.Invoke(null, [| coordFarm; farmExtracted.State; box true |]) :?> bool)
        let opFarmAfter = currentOpProp.GetValue(coordFarm) :?> OperationState
        Assert.Equal(2, opFarmAfter.Day)
        Assert.Equal(OperationOutcome.OperationActive, opFarmAfter.Outcome)
        Assert.True(opFarmAfter.ParishAlert >= 15 + QrfWave.BaseWaveAlertDelta)
        Assert.True(opFarmAfter.HideoutCompromise >= 5 + farmExtracted.Snapshot.BaseExposure.CompromiseDelta))
