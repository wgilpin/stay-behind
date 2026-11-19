module StayBehind.Core.Tests.GarrisonPlannerAndBridgeTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate StayBehind.sln"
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
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        ctx.Unload()

let private buildCatalog (asm: Assembly) (includeGarrison: bool) : Array =
    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", true)
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", true)
    let baseEntranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", true)
    let soldierSpawnType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", true)
    let patrolSpawnType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", true)
    let lootAnchorType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", true)
    let fixtureType = asm.GetType("StayBehind.World.ChunkTacticalFixtureDescriptor", true)

    let mkArr (elemType: Type) (items: obj list) =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i x -> arr.SetValue(x, i))
        arr

    let mkTypedList (elemType: Type) (items: obj list) =
        let listType = typedefof<System.Collections.Generic.List<_>>.MakeGenericType([| elemType |])
        let listObj = Activator.CreateInstance(listType)
        let addM = listType.GetMethod("Add")
        for item in items do
            addM.Invoke(listObj, [| item |]) |> ignore
        listObj

    let mkPatrol (id: string) (pos: Vec3) (wps: Vec3 list) =
        let wpList = mkTypedList typeof<Vec3> (wps |> List.map box)
        Activator.CreateInstance(patrolSpawnType, [| box id; box pos; wpList |])

    let localBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
    let emptySockets = mkArr socketType []
    let emptySoldiers = mkArr soldierSpawnType []
    let emptyPatrols = mkArr patrolSpawnType []
    let emptyVecs = mkArr typeof<Vec3> []
    let emptyLoot = mkArr lootAnchorType []
    let emptyFixtures = mkArr fixtureType []

    let woodlandDesc =
        Activator.CreateInstance(
            chunkType,
            [| box "woodland_base"
               box localBounds
               box emptySockets
               Activator.CreateInstance(baseEntranceType, [| box (Vec3.create 0.0f 0.0f 2.0f); box 4.5f; box true |])
               box (mkArr soldierSpawnType [
                   Activator.CreateInstance(soldierSpawnType, [| box "soldier-1"; box (Vec3.create -1.0f 0.0f 0.0f) |])
                   Activator.CreateInstance(soldierSpawnType, [| box "soldier-2"; box (Vec3.create 1.0f 0.0f 0.0f) |])
                   Activator.CreateInstance(soldierSpawnType, [| box "soldier-3"; box (Vec3.create 0.0f 0.0f -1.0f) |])
                   Activator.CreateInstance(soldierSpawnType, [| box "soldier-4"; box (Vec3.create 0.0f 0.0f 1.0f) |])
               ])
               box emptyPatrols
               box emptyPatrols
               box emptyPatrols
               box (Nullable<Vec3>())
               box emptyVecs
               box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f 28.0f) ])
               box emptyLoot
               box (Nullable<Vec3>())
               box "res://Scenes/Chunks/WoodlandBaseChunk.tscn"
               box emptyFixtures |])

    let farmDesc =
        Activator.CreateInstance(
            chunkType,
            [| box "farmstead_poi"
               box localBounds
               box emptySockets
               null
               box emptySoldiers
               box (mkArr patrolSpawnType [
                   mkPatrol "patrol-1" (Vec3.create 2.0f 0.0f -19.0f) []
                   mkPatrol "patrol-2" (Vec3.create -2.0f 0.0f -19.0f) []
                   mkPatrol "patrol-3" (Vec3.create 0.0f 0.0f -16.0f) []
                   mkPatrol "patrol-4" (Vec3.create 10.0f 0.0f -10.0f) [ Vec3.create 10.0f 0.0f -2.0f ]
               ])
               box (mkArr patrolSpawnType [ mkPatrol "sweep-1" (Vec3.create -12.0f 0.0f 8.0f) [ Vec3.create 8.0f 0.0f 8.0f ] ])
               box emptyPatrols
               box (Nullable<Vec3>(Vec3.create 0.0f 0.0f -19.0f))
               box (mkArr typeof<Vec3> [ box (Vec3.create -18.0f 0.0f -24.0f) ])
               box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f -28.0f) ])
               box (mkArr lootAnchorType [
                   Activator.CreateInstance(lootAnchorType, [| box "loot-barn"; box (Vec3.create -5.0f 0.0f -4.0f) |])
               ])
               box (Nullable<Vec3>())
               box "res://Scenes/Chunks/FarmsteadPoiChunk.tscn"
               box (mkArr fixtureType [
                   Activator.CreateInstance(fixtureType, [| box "breach-wire"; box TacticalFixtureKind.WireFenceBreach; box (Vec3.create -6.0f 0.0f 12.0f); box "Farm Wire" |])
               ]) |])

    let relayDesc =
        Activator.CreateInstance(
            chunkType,
            [| box "roadside_relay_poi"
               box localBounds
               box emptySockets
               null
               box emptySoldiers
               box (mkArr patrolSpawnType [
                   mkPatrol "patrol-1" (Vec3.create 3.0f 0.0f -5.5f) []
                   mkPatrol "patrol-4" (Vec3.create -10.0f 0.0f 5.0f) [ Vec3.create -10.0f 0.0f -5.0f ]
               ])
               box emptyPatrols
               box emptyPatrols
               box (Nullable<Vec3>(Vec3.create 1.5f 0.0f -5.5f))
               box (mkArr typeof<Vec3> [ box (Vec3.create 18.0f 0.0f -24.0f) ])
               box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f -28.0f) ])
               box (mkArr lootAnchorType [
                   Activator.CreateInstance(lootAnchorType, [| box "loot-barn"; box (Vec3.create 4.0f 0.0f 2.0f) |])
               ])
               box (Nullable<Vec3>(Vec3.create -3.0f 0.0f 4.0f))
               box "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn"
               box (mkArr fixtureType [
                   Activator.CreateInstance(fixtureType, [| box "breach-relay-door"; box TacticalFixtureKind.LockedDoorBreach; box (Vec3.create 1.0f 0.0f 3.0f); box "Relay Door" |])
               ]) |])

    let garrisonDesc =
        Activator.CreateInstance(
            chunkType,
            [| box ParishIds.RussianGarrisonPoiChunkId
               box localBounds
               box emptySockets
               null
               box emptySoldiers
               box (mkArr patrolSpawnType [
                   mkPatrol "patrol-1" (Vec3.create -6.0f 0.0f 4.0f) [ Vec3.create -6.0f 0.0f -6.0f ]
                   mkPatrol "patrol-2" (Vec3.create 6.0f 0.0f 4.0f) [ Vec3.create 6.0f 0.0f -6.0f ]
                   mkPatrol "patrol-3" (Vec3.create 0.0f 0.0f -8.0f) []
               ])
               box (mkArr patrolSpawnType [
                   mkPatrol "sweep-1" (Vec3.create 0.0f 0.0f 12.0f) [ Vec3.create 0.0f 0.0f 22.0f ]
               ])
               box emptyPatrols
               box (Nullable<Vec3>())
               box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f -24.0f) ])
               box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f 28.0f) ])
               box (mkArr lootAnchorType [
                   Activator.CreateInstance(lootAnchorType, [| box "loot-garrison-armoury"; box (Vec3.create -8.0f 0.0f -6.0f) |])
                   Activator.CreateInstance(lootAnchorType, [| box "loot-garrison-stores"; box (Vec3.create 8.0f 0.0f 6.0f) |])
               ])
               box (Nullable<Vec3>())
               box "res://Scenes/Chunks/RussianGarrisonPoiChunk.tscn"
               box (mkArr fixtureType [
                   Activator.CreateInstance(fixtureType, [| box "breach-garrison-wire"; box TacticalFixtureKind.WireFenceBreach; box (Vec3.create -12.0f 0.0f -16.0f); box "Garrison Wire" |])
                   Activator.CreateInstance(fixtureType, [| box "breach-garrison-door"; box TacticalFixtureKind.LockedDoorBreach; box (Vec3.create 4.0f 0.0f -4.0f); box "Bunker Door" |])
                   Activator.CreateInstance(fixtureType, [| box "garrison-fuel-depot"; box TacticalFixtureKind.InteriorThermiteTarget; box (Vec3.create -8.0f 0.0f 2.0f); box "Fuel Depot" |])
                   Activator.CreateInstance(fixtureType, [| box "garrison-hq-dump"; box TacticalFixtureKind.ExteriorPe8Target; box (Vec3.create 6.0f 0.0f -2.0f); box "Garrison HQ Dump" |])
               ]) |])

    if includeGarrison then
        mkArr chunkType [ woodlandDesc; farmDesc; relayDesc; garrisonDesc ]
    else
        mkArr chunkType [ woodlandDesc; farmDesc; relayDesc ]

[<Fact>]
let ``ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads`` () =
    // AC-1: Verify 14-arg, 15-arg, and new 17-arg RaidMapDefinitionDto constructors + Interop mapping
    let baseEntrance : BaseEntranceZone = { Center = Vec3.create 0.0f 0.0f 86.0f; Radius = 4.5f; IsWoodland = true }
    let bounds = ParishGenerator.ParishBounds
    let squads = [| { SoldierSpawnDto.Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 86.0f } |]
    let patrols = [| { PatrolAiSpawnDto.Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -70.0f; Waypoints = Array.empty } |]

    let dto14 =
        RaidMapDefinitionDto(
            "farmstead", bounds, baseEntrance, squads, patrols, Array.empty, Array.empty,
            false, Vec3.zero, Array.empty, Array.empty, Array.empty, false, Vec3.zero)
    Assert.False(dto14.HasGarrisonQrfAnchor)
    Assert.Equal(Vec3.zero, dto14.GarrisonQrfAnchor)

    let dto15 =
        RaidMapDefinitionDto(
            "farmstead", bounds, baseEntrance, squads, patrols, Array.empty, Array.empty,
            false, Vec3.zero, Array.empty, Array.empty, Array.empty, false, Vec3.zero, Array.empty)
    Assert.False(dto15.HasGarrisonQrfAnchor)
    Assert.Equal(Vec3.zero, dto15.GarrisonQrfAnchor)

    let explicitGateAnchor = Vec3.create 3.5f 0.0f -62.0f
    let dto17 =
        RaidMapDefinitionDto(
            ParishIds.ParishSectorSiteId, bounds, baseEntrance, squads, patrols, Array.empty, Array.empty,
            false, Vec3.zero, [| explicitGateAnchor |], Array.empty, Array.empty, false, Vec3.zero, Array.empty,
            true, explicitGateAnchor)
    Assert.True(dto17.HasGarrisonQrfAnchor)
    Assert.Equal(explicitGateAnchor, dto17.GarrisonQrfAnchor)

    let scenario15 = Interop.CreateScenarioFromMapDefinition dto15
    Assert.Equal(None, scenario15.GarrisonQrfAnchor)

    let scenario17 = Interop.CreateScenarioFromMapDefinition dto17
    Assert.Equal(Some explicitGateAnchor, scenario17.GarrisonQrfAnchor)

    let op = Interop.CreateNewParishOperationWithSeed 23u
    let raid17 = Interop.BeginRaidWithMap op dto17
    Assert.Equal(Some explicitGateAnchor, raid17.GarrisonQrfAnchor)

    // AC-2: ParishLayoutPlanner binds RussianGarrison gate QrfEntryAnchor, patrols, containers, and fixtures
    let mutable bp = Unchecked.defaultof<ParishBlueprintDto>
    Assert.True(Interop.TryGetParishBlueprint(op, &bp))

    withStayBehindAssembly (fun _ asm ->
        let plannerType = asm.GetType("StayBehind.World.ParishLayoutPlanner", true)
        let raidPlannerType = asm.GetType("StayBehind.World.RaidLayoutPlanner", true)
        let planMethod = plannerType.GetMethod("Plan", BindingFlags.Public ||| BindingFlags.Static)
        let transformPoint = raidPlannerType.GetMethod("TransformPoint", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(planMethod)

        let fullCatalog = buildCatalog asm true
        let mapDef = planMethod.Invoke(null, [| box bp; box fullCatalog |]) :?> RaidMapDefinitionDto

        let expectedGateWorld =
            transformPoint.Invoke(
                null,
                [| box bp.RussianGarrison.Origin; box bp.RussianGarrison.RotationDegrees; box (Vec3.create 0.0f 0.0f -24.0f) |]) :?> Vec3

        Assert.True(mapDef.HasGarrisonQrfAnchor)
        Assert.Equal(expectedGateWorld.X, mapDef.GarrisonQrfAnchor.X, 3)
        Assert.Equal(expectedGateWorld.Z, mapDef.GarrisonQrfAnchor.Z, 3)
        Assert.Contains(mapDef.QrfEntryAnchors, fun a -> MathF.Abs(a.X - expectedGateWorld.X) < 1e-3f && MathF.Abs(a.Z - expectedGateWorld.Z) < 1e-3f)

        // All Garrison patrols, containers, and fixtures namespaced under russian_garrison_poi:* with zero collisions
        let allPatrolIds =
            Array.concat
                [ mapDef.BivouacPatrolSpawns |> Array.map (fun p -> p.Id)
                  mapDef.SweepPatrolSpawns |> Array.map (fun p -> p.Id)
                  mapDef.ReinforcementSpawns |> Array.map (fun p -> p.Id) ]
        Assert.Equal(allPatrolIds.Length, (allPatrolIds |> Array.distinct).Length)
        for pid in [ "russian_garrison_poi:patrol-1"; "russian_garrison_poi:patrol-2"; "russian_garrison_poi:patrol-3"; "russian_garrison_poi:sweep-1" ] do
            Assert.Contains(pid, allPatrolIds)

        let lootIds = mapDef.LootAnchors |> Array.map (fun l -> l.NodeId)
        Assert.Equal(lootIds.Length, (lootIds |> Array.distinct).Length)
        Assert.Contains("russian_garrison_poi:loot-garrison-armoury", lootIds)
        Assert.Contains("russian_garrison_poi:loot-garrison-stores", lootIds)

        let fixtureIds = mapDef.TacticalFixtures |> Array.map (fun f -> f.NodeId)
        Assert.Equal(fixtureIds.Length, (fixtureIds |> Array.distinct).Length)
        Assert.Contains("russian_garrison_poi:breach-garrison-wire", fixtureIds)
        Assert.Contains("russian_garrison_poi:breach-garrison-door", fixtureIds)
        Assert.Contains("russian_garrison_poi:garrison-fuel-depot", fixtureIds)
        Assert.Contains("russian_garrison_poi:garrison-hq-dump", fixtureIds)

        let fuelFixture = mapDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "russian_garrison_poi:garrison-fuel-depot")
        let hqFixture = mapDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "russian_garrison_poi:garrison-hq-dump")
        Assert.Equal(TacticalFixtureKind.InteriorThermiteTarget, fuelFixture.Kind)
        Assert.Equal(TacticalFixtureKind.ExteriorPe8Target, hqFixture.Kind)

        // Hydrated garrison sentries are armoured (bivouac at alert 0, sweep at alert >= 40)
        let hydratedRaid = Interop.BeginRaidWithMap op mapDef
        Assert.Equal(Some expectedGateWorld, hydratedRaid.GarrisonQrfAnchor)
        for pid in [ "russian_garrison_poi:patrol-1"; "russian_garrison_poi:patrol-2"; "russian_garrison_poi:patrol-3" ] do
            Assert.True(hydratedRaid.Patrol.[ActorId pid].IsArmoured, $"Expected {pid} to be armoured")
        let sweepRaid = Interop.BeginRaidWithMap { op with ParishAlert = 45 } mapDef
        Assert.True(sweepRaid.Patrol.[ActorId "russian_garrison_poi:sweep-1"].IsArmoured, "Expected russian_garrison_poi:sweep-1 to be armoured")
        Assert.True(hydratedRaid.LootNodes.ContainsKey(NodeId "russian_garrison_poi:loot-garrison-armoury"))
        Assert.True(hydratedRaid.LootNodes.ContainsKey(NodeId "russian_garrison_poi:loot-garrison-stores"))

        // Legacy 3-descriptor test catalog fallback to blueprint.RussianGarrison.Origin
        let legacyCatalog = buildCatalog asm false
        let fallbackMapDef = planMethod.Invoke(null, [| box bp; box legacyCatalog |]) :?> RaidMapDefinitionDto
        Assert.True(fallbackMapDef.HasGarrisonQrfAnchor)
        Assert.Equal(bp.RussianGarrison.Origin.X, fallbackMapDef.GarrisonQrfAnchor.X, 3)
        Assert.Equal(bp.RussianGarrison.Origin.Z, fallbackMapDef.GarrisonQrfAnchor.Z, 3))

[<Fact>]
let ``Parish_raid_bridge_hydrates_25s_muster_and_presents_8_man_Garrison_QRF_wave_and_sabotage_labels_under_600_lines`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", true)
        let plannerType = asm.GetType("StayBehind.World.ParishLayoutPlanner", true)
        let threatAudioType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter", true)
        let cueType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+QrfWaveArrivalCue", true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", true)
        let lootType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", true)
        let occType = asm.GetType("StayBehind.Presentation.OccupationVisibilityController", true)
        let anchorType = asm.GetType("StayBehind.Presentation.OccupationPropAnchor", true)

        let createParishSeed = coordType.GetMethod("CreateParishWithSeed", publicStatic)
        let tryGetBlueprint = coordType.GetMethod("TryGetParishBlueprint", publicInstance)
        let queueRaid = coordType.GetMethod("QueueRaid", publicInstance)
        let consumeOrBegin = coordType.GetMethod("ConsumeOrBeginRaidForMap", publicInstance)
        let planMethod = plannerType.GetMethod("Plan", publicStatic)

        let coord = createParishSeed.Invoke(null, [| box 37u |])
        let bpArgs : obj[] = [| null |]
        Assert.True(tryGetBlueprint.Invoke(coord, bpArgs) :?> bool)
        let bp = bpArgs.[0] :?> ParishBlueprintDto

        let fullCatalog = buildCatalog asm true
        let mapDef = planMethod.Invoke(null, [| box bp; box fullCatalog |]) :?> RaidMapDefinitionDto

        Assert.NotNull(queueRaid.Invoke(coord, Array.empty))
        let raid0 = consumeOrBegin.Invoke(coord, [| box mapDef |]) :?> SimulationState
        Assert.Equal(25.0f, raid0.QrfTriggerDurationSeconds)
        Assert.Equal(Some mapDef.GarrisonQrfAnchor, raid0.GarrisonQrfAnchor)

        // Trigger QRF from alerted Garrison sentry -> 25s muster countdown
        let alerted =
            { raid0 with
                Soldiers = raid0.Soldiers |> Map.map (fun _ s -> { s with Hp = 500 })
                Patrol =
                    raid0.Patrol
                    |> Map.change (ActorId "russian_garrison_poi:patrol-1") (Option.map (fun m ->
                        { m with
                            Awareness = 1.0f
                            Posture = Engaging
                            KnownThreatPosition = Some mapDef.GarrisonQrfAnchor })) }

        let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)
        let mutable curTrigger = alerted
        let triggerEvents = ResizeArray<SimEventDto>()
        for _ in 1 .. 20 do
            if curTrigger.QrfWaveState = Dormant then
                let s = Interop.Step curTrigger 0.25f Array.empty emptySensors
                triggerEvents.AddRange(s.Events)
                curTrigger <- s.State
        Assert.Contains(triggerEvents, fun e -> e.Kind = SimEventKind.RadioCallStarted)
        Assert.Contains(triggerEvents, fun e -> e.Kind = SimEventKind.QrfTriggered)
        match curTrigger.QrfWaveState with
        | Countdown rem -> Assert.InRange(rem, 24.5f, 25.0f)
        | other -> Assert.Fail($"Expected 25s Countdown on hydrated parish raid, got {other}")

        // Advance muster countdown -> Wave 1 spawns 8 armoured troopers at GarrisonQrfAnchor
        let waveReady =
            { curTrigger with
                QrfWaveState = Countdown 0.1f
                QrfRemainingSeconds = Some 0.1f }
        let waveStep = Interop.Step waveReady 0.2f Array.empty emptySensors
        let waveEv = waveStep.Events |> Array.find (fun e -> e.Kind = SimEventKind.QrfWaveSpawned)
        Assert.Equal(8, waveEv.RemainingHp)
        Assert.Equal(mapDef.GarrisonQrfAnchor.X, waveEv.Position.X, 3)
        Assert.Equal(mapDef.GarrisonQrfAnchor.Z, waveEv.Position.Z, 3)

        let w1Troopers =
            waveStep.Snapshot.Patrol
            |> Array.filter (fun p -> p.Id.StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
        Assert.Equal(8, w1Troopers.Length)
        Assert.All(w1Troopers, fun p ->
            Assert.True(p.IsQrfMember)
            Assert.True(p.IsArmoured))

        // ThreatAudioPresenter resolves 3D arrival cue at Garrison gate
        let resolveCue = threatAudioType.GetMethod("ResolveQrfWaveArrivalCue", publicStatic)
        let cue = resolveCue.Invoke(null, [| box waveEv; box 0.5f |])
        Assert.True(cueType.GetProperty("ShouldPlay").GetValue(cue) :?> bool)
        Assert.Equal(8, cueType.GetProperty("SpawnedCount").GetValue(cue) :?> int)
        let cuePos = cueType.GetProperty("Position").GetValue(cue) :?> Vec3
        Assert.Equal(mapDef.GarrisonQrfAnchor.X, cuePos.X, 3)
        Assert.Equal(mapDef.GarrisonQrfAnchor.Z, cuePos.Z, 3)

        // TacticalHud surfaces Wave 1 status & armoured count
        let formatQrf = hudType.GetMethod("FormatQrfStatusText", publicStatic)
        let formatHeader = hudType.GetMethod("FormatQrfCountdownHeaderText", publicStatic)
        let formatPatrol = hudType.GetMethod("FormatPatrolStatusText", publicStatic)
        Assert.Contains("WAVE 1", formatQrf.Invoke(null, [| box waveStep.Snapshot |]) :?> string)
        Assert.Contains("QRF WAVE 1 DEPLOYED", formatHeader.Invoke(null, [| box waveStep.Snapshot |]) :?> string)
        Assert.Contains("ARMOUR", formatPatrol.Invoke(null, [| box waveStep.Snapshot |]) :?> string)

        // LootInteractablePresenter displays & labels discovered Garrison fuel/HQ sabotage fixtures
        let shouldDisplayFixture = lootType.GetMethod("ShouldDisplayTacticalFixture", publicStatic)
        let shouldDisplayInParish = lootType.GetMethod("ShouldDisplayTacticalFixtureInParish", publicStatic)
        let formatFixtureLabel = lootType.GetMethod("FormatTacticalFixtureLabelText", publicStatic)
        let collectNewIds = occType.GetMethod("CollectNewlyDiscoveredOccupationIds", publicStatic)

        let fuelSnap = waveStep.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "russian_garrison_poi:garrison-fuel-depot")
        let hqSnap = waveStep.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "russian_garrison_poi:garrison-hq-dump")

        Assert.True(shouldDisplayFixture.Invoke(null, [| box fuelSnap |]) :?> bool, "Expected intact Garrison fuel depot to be displayable")
        Assert.True(shouldDisplayFixture.Invoke(null, [| box hqSnap |]) :?> bool, "Expected intact Garrison HQ dump to be displayable")
        Assert.Contains("[BURN WITH THERMITE]", formatFixtureLabel.Invoke(null, [| box fuelSnap |]) :?> string)
        Assert.Contains("[PLANT PE8]", formatFixtureLabel.Invoke(null, [| box hqSnap |]) :?> string)

        let emptyDiscovered : System.Collections.Generic.IReadOnlyCollection<string> = [||]
        Assert.False(shouldDisplayInParish.Invoke(null, [| box fuelSnap; box true; box false; box emptyDiscovered |]) :?> bool)
        Assert.True(shouldDisplayInParish.Invoke(null, [| box fuelSnap; box true; box true; box emptyDiscovered |]) :?> bool)

        let emptyAnchors = Array.CreateInstance(anchorType, 0)
        let spotGarrison = Func<float32, float32, bool>(fun x z ->
            (MathF.Abs(x - fuelSnap.Position.X) < 1.0f && MathF.Abs(z - fuelSnap.Position.Z) < 1.0f)
            || (MathF.Abs(x - hqSnap.Position.X) < 1.0f && MathF.Abs(z - hqSnap.Position.Z) < 1.0f))
        let discovered = collectNewIds.Invoke(null, [| box waveStep.Snapshot; box emptyAnchors; box spotGarrison |]) :?> string[]
        Assert.Contains("russian_garrison_poi:garrison-fuel-depot", discovered)
        Assert.Contains("russian_garrison_poi:garrison-hq-dump", discovered)

        let discoveredSet : System.Collections.Generic.IReadOnlyCollection<string> = discovered
        Assert.True(shouldDisplayInParish.Invoke(null, [| box hqSnap; box true; box false; box discoveredSet |]) :?> bool)

        let burningFuel = { fuelSnap with State = TacticalFixtureStateKind.BurningThermite; TimerRemainingSeconds = 6.0f }
        let armedHq = { hqSnap with State = TacticalFixtureStateKind.DelayArmed; TimerRemainingSeconds = 55.0f }
        Assert.False(shouldDisplayFixture.Invoke(null, [| box burningFuel |]) :?> bool)
        Assert.False(shouldDisplayFixture.Invoke(null, [| box armedHq |]) :?> bool)

        // File size caps & partial invariants
        let gameDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts")
        let filesToCheck =
            [ Path.Combine(gameDir, "World", "ParishLayoutPlanner.cs"), 400
              Path.Combine(gameDir, "Presentation", "LootInteractablePresenter.cs"), 550
              Path.Combine(gameDir, "Presentation", "LootInteractablePresenter.Props.cs"), 600
              Path.Combine(gameDir, "Presentation", "ThreatAudioPresenter.cs"), 600
              Path.Combine(gameDir, "Presentation", "ThreatAudioPresenter.FootstepsAndGunfire.cs"), 600
              Path.Combine(gameDir, "CoreBridge", "SimulationHost.cs"), 600
              Path.Combine(gameDir, "CoreBridge", "OperationSession.cs"), 600
              Path.Combine(gameDir, "Presentation", "TacticalHud.cs"), 600 ]
        for (path, maxLines) in filesToCheck do
            let lines = File.ReadAllLines(path).Length
            Assert.True(lines < maxLines, $"Expected {Path.GetFileName(path)} < {maxLines} lines, got {lines}")
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(path))

        let presDir = Path.Combine(gameDir, "Presentation")
        Assert.Equal(2, Directory.GetFiles(presDir, "ThreatAudioPresenter*.cs").Length)
        Assert.Equal(3, Directory.GetFiles(presDir, "AmbienceAndUiAudioPresenter*.cs").Length))

