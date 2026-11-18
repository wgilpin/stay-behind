module StayBehind.Core.Tests.BreachSensorsAndHudTests

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Runtime.Loader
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

    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        ctx.Unload()

[<Fact>]
let ``Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor`` () =
    withStayBehindAssembly (fun _ asm ->
        let anchorKindType = asm.GetType("StayBehind.World.ChunkAnchorKind", throwOnError = true)
        Assert.Equal(12, Convert.ToInt32(Enum.Parse(anchorKindType, "WireFenceBreach")))
        Assert.Equal(13, Convert.ToInt32(Enum.Parse(anchorKindType, "LockedDoorBreach")))

        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let plannerType = asm.GetType("StayBehind.World.RaidLayoutPlanner", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
        let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
        let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
        let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
        let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)
        let fixtureDescType = asm.GetType("StayBehind.World.ChunkTacticalFixtureDescriptor", throwOnError = true)

        let mkSocket (name: string) (pos: Vec3) (normal: Vec3) =
            Activator.CreateInstance(socketType, [| box name; box pos; box normal; box "flat_60m" |])
        let mkSoldier (id: string) (pos: Vec3) =
            Activator.CreateInstance(soldierType, [| box id; box pos |])
        let mkLoot (id: string) (pos: Vec3) =
            Activator.CreateInstance(lootType, [| box id; box pos |])
        let mkFixture (id: string) (kind: TacticalFixtureKind) (pos: Vec3) (label: string) =
            Activator.CreateInstance(fixtureDescType, [| box id; box kind; box pos; box label |])
        let mkArr (elemType: Type) (items: obj list) =
            let arr = Array.CreateInstance(elemType, items.Length)
            items |> List.iteri (fun i x -> arr.SetValue(x, i))
            box arr

        let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f

        // 14-arg legacy ChunkDescriptor ctor succeeds and leaves TacticalFixtures empty
        let woodland =
            Activator.CreateInstance(
                chunkType,
                [| box "woodland_base"
                   box bounds60
                   mkArr socketType [ mkSocket "North" (Vec3.create 0.0f 0.0f -30.0f) (Vec3.create 0.0f 0.0f -1.0f) ]
                   Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box true |])
                   mkArr soldierType
                       [ mkSoldier "soldier-1" (Vec3.create -4.5f 0.0f 20.0f)
                         mkSoldier "soldier-2" (Vec3.create -1.5f 0.0f 20.0f)
                         mkSoldier "soldier-3" (Vec3.create 1.5f 0.0f 20.0f)
                         mkSoldier "soldier-4" (Vec3.create 4.5f 0.0f 20.0f) ]
                   null; null; null; null; null; null; null; null
                   box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])

        let legacyFixes = chunkType.GetProperty("TacticalFixtures").GetValue(woodland) :?> System.Collections.IEnumerable
        Assert.Empty(legacyFixes)

        // 15-arg ChunkDescriptor ctor carries WireFenceBreach and LockedDoorBreach through RaidLayoutPlanner.Plan
        let wireLocal = Vec3.create -14.0f 0.0f -12.0f
        let doorLocal = Vec3.create 8.5f 0.0f -13.2f
        let poi =
            Activator.CreateInstance(
                chunkType,
                [| box "farmstead_poi"
                   box bounds60
                   mkArr socketType [ mkSocket "South" (Vec3.create 0.0f 0.0f 30.0f) (Vec3.create 0.0f 0.0f 1.0f) ]
                   null
                   null
                   mkArr patrolType []
                   mkArr patrolType []
                   null
                   null
                   box [| Vec3.create 0.0f 0.0f -26.0f |]
                   box [| Vec3.create 0.0f 0.0f -26.0f |]
                   mkArr lootType [ mkLoot "loot-barn" (Vec3.create 6.0f 0.0f -10.0f) ]
                   box (Nullable<Vec3>(Vec3.create 0.0f 0.0f -14.0f))
                   box "res://Scenes/Chunks/FarmsteadPoiChunk.tscn"
                   mkArr fixtureDescType
                       [ mkFixture "breach-farm-wire" TacticalFixtureKind.WireFenceBreach wireLocal "West Flank Wire"
                         mkFixture "breach-farm-barn-door" TacticalFixtureKind.LockedDoorBreach doorLocal "Barn Door" ] |])

        let catalog = mkArr chunkType [ woodland; poi ]
        let parseMethod = loaderType.GetMethod("ParseJson", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod =
            plannerType.GetMethods(BindingFlags.Public ||| BindingFlags.Static)
            |> Array.find (fun m ->
                m.Name = "Plan"
                && m.GetParameters().Length = 2
                && m.GetParameters().[1].ParameterType.Name.StartsWith("IEnumerable", StringComparison.Ordinal))

        // Place POI rotated 90 deg at (60, 0, -60) with socket at (0, 0, -30) -> wait: local South (0, 0, 30) rotated 90 deg = (30, 0, 0),
        // so place POI at (-30, 0, -60) with West-facing? Wait: 90 deg rotates (x, z) -> (z, -x), so (0, 30) -> (30, 0) (East),
        // or 180 deg rotates (0, 30) -> (0, -30) (North). Let's use 90 deg at (0, 0, -60) with East socket on woodland or 180 deg!
        let recipeJson =
            """
            {
              "siteId": "farmstead_breach_test",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "poi", "chunkId": "farmstead_poi", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 90, "isPrimaryPoi": true }
              ],
              "connections": []
            }
            """
        let recipe = parseMethod.Invoke(null, [| box recipeJson |])
        let mapDef = planMethod.Invoke(null, [| recipe; catalog |]) :?> RaidMapDefinitionDto

        Assert.Equal(2, mapDef.TacticalFixtures.Length)
        let transformPointMethod = plannerType.GetMethod("TransformPoint", BindingFlags.Public ||| BindingFlags.Static)
        let expectedWireWorld = transformPointMethod.Invoke(null, [| box (Vec3.create 0.0f 0.0f -60.0f); box 90; box wireLocal |]) :?> Vec3
        let expectedDoorWorld = transformPointMethod.Invoke(null, [| box (Vec3.create 0.0f 0.0f -60.0f); box 90; box doorLocal |]) :?> Vec3

        let wireDto = mapDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "breach-farm-wire")
        let doorDto = mapDef.TacticalFixtures |> Array.find (fun f -> f.NodeId = "breach-farm-barn-door")
        Assert.Equal(TacticalFixtureKind.WireFenceBreach, wireDto.Kind)
        Assert.Equal("West Flank Wire", wireDto.Label)
        Assert.True(Vec3.distance wireDto.Position expectedWireWorld < 0.01f)
        Assert.Equal(TacticalFixtureKind.LockedDoorBreach, doorDto.Kind)
        Assert.Equal("Barn Door", doorDto.Label)
        Assert.True(Vec3.distance doorDto.Position expectedDoorWorld < 0.01f)

        // Hydrate SimulationState via Interop.BeginRaidWithMap & verify AC-2 sensors + CommandController gating
        let op = Operation.createNew ()
        let raidState = Interop.BeginRaidWithMap op mapDef
        let lockedSnap = Interop.ToSnapshot raidState

        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let resolveNavMethod = sensorType.GetMethod("TryResolveSoldierNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveNavMethod)

        let tryNav (snap: SimulationSnapshotDto) (soldier: SoldierSnapshotDto) =
            let args : obj[] = [| box snap; box soldier; box Vec3.zero |]
            let ok = resolveNavMethod.Invoke(null, args) :?> bool
            ok, (args.[2] :?> Vec3)

        let s1Template = lockedSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let s1InteractWire = { s1Template with OrderKind = OrderKind.Interact; InteractTargetId = "breach-farm-wire" }
        let (okWireNav, wireNavPos) = tryNav lockedSnap s1InteractWire
        Assert.True(okWireNav)
        Assert.True(Vec3.distance wireNavPos expectedWireWorld < 0.01f)

        // CommsRelay nav target resolves when CanRigRelay = true, returns false when false
        let relayLoot : LootNodeSnapshotDto =
            { Id = "relay-comms"
              Kind = LootNodeKind.CommsRelay
              Position = Vec3.create 5.0f 0.0f -74.0f
              Label = "Comms Relay"
              Contents = Array.empty
              SearchDurationSeconds = 4.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }
        let crateLoot : LootNodeSnapshotDto =
            { Id = "loot-barn"
              Kind = LootNodeKind.Container
              Position = Vec3.create 3.0f 0.0f -66.0f
              Label = "Barn Crate"
              Contents = [| { Kind = SupplyKind.Rations; Quantity = 2; WeightClass = SupplyWeightClass.Light } |]
              SearchDurationSeconds = 2.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = 0.0f }

        let openFixtures =
            lockedSnap.TacticalFixtures
            |> Array.map (fun f ->
                if f.Id = "breach-farm-wire" then
                    { f with State = TacticalFixtureStateKind.Open; IsLocked = false; IsOpen = true }
                else
                    f)

        let relayReadySnap =
            SimulationSnapshotDto(
                lockedSnap.ElapsedSeconds,
                lockedSnap.Soldiers,
                lockedSnap.Patrol,
                lockedSnap.IsPatrolRouted,
                lockedSnap.Outcome,
                lockedSnap.PatrolRetreatExit,
                lockedSnap.HasBergenCache,
                lockedSnap.BergenCachePosition,
                lockedSnap.FirstAidKits,
                lockedSnap.ExtractedSoldierIds,
                lockedSnap.LostSoldierIds,
                lockedSnap.Drone,
                lockedSnap.Weather,
                lockedSnap.EffectiveSightRange,
                lockedSnap.Roe,
                lockedSnap.PatrolGoal,
                lockedSnap.HasCampfire,
                lockedSnap.CampfirePosition,
                lockedSnap.PatrolFallbackState,
                lockedSnap.CanExtract,
                [| relayLoot; crateLoot |],
                lockedSnap.CachedBergenLoot,
                lockedSnap.TrackAmmo,
                lockedSnap.EnablePatrolRunners,
                lockedSnap.EscapedRunnerIds,
                lockedSnap.IsQrfEnabled,
                lockedSnap.HasQrfTimer,
                lockedSnap.QrfRemainingSeconds,
                true,
                false,
                true,
                lockedSnap.MapBounds,
                lockedSnap.HasBaseEntrance,
                lockedSnap.BaseEntranceZone,
                lockedSnap.CanRetreatMapEdge,
                lockedSnap.HasBaseExposure,
                lockedSnap.BaseExposure,
                lockedSnap.QrfPhase,
                lockedSnap.QrfWaveCount,
                lockedSnap.IsQrfWaveActive,
                lockedSnap.ActiveGrenades,
                lockedSnap.HasSiteRadioConfirmTimer,
                lockedSnap.SiteRadioConfirmRemainingSeconds,
                openFixtures)

        let (okRelayNav, relayNavPos) = tryNav relayReadySnap { s1Template with OrderKind = OrderKind.Interact; InteractTargetId = "relay-comms" }
        Assert.True(okRelayNav)
        Assert.True(Vec3.distance relayNavPos relayLoot.Position < 0.01f)

        let (okCrateNav, crateNavPos) = tryNav relayReadySnap { s1Template with OrderKind = OrderKind.Interact; InteractTargetId = "loot-barn" }
        Assert.True(okCrateNav)
        Assert.True(Vec3.distance crateNavPos crateLoot.Position < 0.01f)

        let (okOpenWireNav, _) = tryNav relayReadySnap s1InteractWire
        Assert.False(okOpenWireNav)

        let (okDoorNav, doorNavPos) = tryNav relayReadySnap { s1Template with OrderKind = OrderKind.Interact; InteractTargetId = "breach-farm-barn-door" }
        Assert.True(okDoorNav)
        Assert.True(Vec3.distance doorNavPos expectedDoorWorld < 0.01f)

        // CommandController.CanInteractWithLootNode remains single unambiguous 2-arg static method;
        // CommandController.CanSoldierInteractWithNode gates breaches on matching EntryTool
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let canInteractLoot = cmdType.GetMethod("CanInteractWithLootNode", publicStatic)
        Assert.NotNull(canInteractLoot)
        Assert.Equal(2, canInteractLoot.GetParameters().Length)

        let canSoldierInteract = cmdType.GetMethod("CanSoldierInteractWithNode", publicStatic)
        Assert.NotNull(canSoldierInteract)

        let canInteract (snap: SimulationSnapshotDto) (soldierId: string) (nodeId: string) =
            canSoldierInteract.Invoke(null, [| box snap; box soldierId; box nodeId |]) :?> bool

        // soldier-1 = BoltCutters, soldier-3 = PryBar, soldier-4 = None
        Assert.True(canInteract lockedSnap "soldier-1" "breach-farm-wire")
        Assert.False(canInteract lockedSnap "soldier-1" "breach-farm-barn-door")
        Assert.False(canInteract lockedSnap "soldier-3" "breach-farm-wire")
        Assert.True(canInteract lockedSnap "soldier-3" "breach-farm-barn-door")
        Assert.False(canInteract lockedSnap "soldier-4" "breach-farm-wire")
        Assert.False(canInteract lockedSnap "soldier-4" "breach-farm-barn-door")

        // Open breach cannot be interacted with; CommsRelay is no longer interactable (sabotage is planted via PE8/thermite kit items); LootNode needs non-empty contents
        Assert.False(canInteract relayReadySnap "soldier-1" "breach-farm-wire")
        Assert.False(canInteract relayReadySnap "soldier-4" "relay-comms")
        Assert.True(canInteract relayReadySnap "soldier-4" "loot-barn")

        // Right-click raycast candidate resolution dispatches Interact only for matching tool
        let hitType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let tryResolveRightClick = cmdType.GetMethod("TryResolveRightClickCommand", publicStatic)
        Assert.NotNull(hitType)
        Assert.NotNull(tryResolveRightClick)

        let wireCandidate =
            Activator.CreateInstance(
                hitType,
                [| box 32u
                   box false
                   box true
                   box "breach-farm-wire"
                   box (null: string)
                   box expectedWireWorld |])
        let hitArr = Array.CreateInstance(hitType, 1)
        hitArr.SetValue(wireCandidate, 0)

        let argsS1 : obj[] = [| box lockedSnap; box "soldier-1"; box hitArr; box (Unchecked.defaultof<PlayerCommandDto>) |]
        Assert.True(tryResolveRightClick.Invoke(null, argsS1) :?> bool)
        let cmdS1 = argsS1.[3] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.Interact, cmdS1.Kind)
        Assert.Equal("soldier-1", cmdS1.ActorId)
        Assert.Equal("breach-farm-wire", cmdS1.TargetId)

        let argsS4 : obj[] = [| box lockedSnap; box "soldier-4"; box hitArr; box (Unchecked.defaultof<PlayerCommandDto>) |]
        Assert.False(tryResolveRightClick.Invoke(null, argsS4) :?> bool)
    )

[<Fact>]
let ``CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let scriptsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts")
        let presDir = Path.Combine(scriptsDir, "Presentation")

        // AC-3: File split & < 750 lines across all .cs files in src/StayBehind/Scripts/ + zero BoxMesh
        let covertCuesPath = Path.Combine(presDir, "CombatAudioPresenter.CovertCues.cs")
        let combatMainPath = Path.Combine(presDir, "CombatAudioPresenter.cs")
        Assert.True(File.Exists(covertCuesPath), $"Expected CombatAudioPresenter.CovertCues.cs at {covertCuesPath}")
        Assert.Equal(3, Directory.GetFiles(presDir, "AmbienceAndUiAudioPresenter*.cs").Length)
        Assert.Equal(2, Directory.GetFiles(presDir, "ThreatAudioPresenter*.cs").Length)

        for csFile in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories) do
            let lineCount = File.ReadAllLines(csFile).Length
            let relPath = Path.GetRelativePath(scriptsDir, csFile)
            Assert.True(lineCount < 750, $"Expected {relPath} < 750 lines, found {lineCount}")
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(csFile))

        let combatMainText = File.ReadAllText(combatMainPath)
        for token in
            [ "StepEventsDispatched"
              "PauseChanged"
              "ResolveShotFiredCueKeys"
              "ResolveWoundAndRevivalCueKeys"
              "TryResolveActionOrStingCue"
              "CorpseDiscovered"
              "CheckInMissed"
              "SimEventKind.PatrolRouted"
              "\"sting_patrol_routed\""
              "Active2DPlayerCount"
              "Play2DCue" ] do
            Assert.Contains(token, combatMainText)

        // AC-3: CombatAudioPresenter reflection for covert breach PCM byte[] + TryResolveActionOrStingCue
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance
        let audioType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let buildPcm = audioType.GetMethod("BuildCovertProceduralPcm16Data", publicStatic)
        let resolveAction = audioType.GetMethod("TryResolveActionOrStingCue", publicStatic)
        Assert.NotNull(buildPcm)
        Assert.NotNull(resolveAction)

        let wirePcm = buildPcm.Invoke(null, [| box "sfx_breach_wire" |]) :?> byte[]
        let pryPcm = buildPcm.Invoke(null, [| box "sfx_breach_pry" |]) :?> byte[]
        for (key, pcm) in [ "sfx_breach_wire", wirePcm; "sfx_breach_pry", pryPcm ] do
            Assert.True(pcm.Length >= 4000 && pcm.Length % 2 = 0, $"Expected valid PCM16 buffer for {key}")
            let mutable peak = 0
            for i in 0 .. 2 .. pcm.Length - 2 do
                let sample = abs (int (BitConverter.ToInt16(pcm, i)))
                if sample > peak then peak <- sample
            Assert.True(peak > 1000, $"Expected audible peak > 1000 for {key}, got {peak}")
        Assert.NotEqual<byte[]>(wirePcm, pryPcm)

        let makeBreachEv (targetId: string) : SimEventDto =
            { Kind = SimEventKind.BreachOpened
              ActorId = "soldier-1"
              TargetId = targetId
              Position = Vec3.create -14.0f 0.0f -12.0f
              TargetPosition = Vec3.create -14.0f 0.0f -12.0f
              Hit = true
              Damage = 0
              RemainingHp = 0
              AcousticTier = AcousticTier.MeleeSilent }

        let resolveEv (ev: SimEventDto) =
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolveAction.Invoke(null, args) :?> bool
            ok, (args.[1] :?> string), (args.[2] :?> bool)

        let (okWire, wireCue, wireIs2D) = resolveEv (makeBreachEv "breach-farm-wire")
        let (okDoor, doorCue, doorIs2D) = resolveEv (makeBreachEv "breach-farm-barn-door")
        let (okRelayWire, relayWireCue, _) = resolveEv (makeBreachEv "breach-relay-wire")
        let (okRelayDoor, relayDoorCue, _) = resolveEv (makeBreachEv "breach-relay-backroom-door")
        Assert.True(okWire)
        Assert.True(okDoor)
        Assert.True(okRelayWire)
        Assert.True(okRelayDoor)
        Assert.Equal("sfx_breach_wire", wireCue)
        Assert.Equal("sfx_breach_pry", doorCue)
        Assert.Equal("sfx_breach_wire", relayWireCue)
        Assert.Equal("sfx_breach_pry", relayDoorCue)
        Assert.False(wireIs2D)
        Assert.False(doorIs2D)

        // AC-4: LootInteractablePresenter breach markers
        let lootType = asm.GetType("StayBehind.Presentation.LootInteractablePresenter", throwOnError = true)
        Assert.NotNull(lootType.GetMethod("ShouldDisplayLootNode", publicStatic))
        Assert.NotNull(lootType.GetMethod("FormatLootNodeLabelText", publicStatic))
        let shouldDisplayFixture = lootType.GetMethod("ShouldDisplayTacticalFixture", publicStatic)
        let formatFixtureLabel = lootType.GetMethod("FormatTacticalFixtureLabelText", publicStatic)
        Assert.NotNull(shouldDisplayFixture)
        Assert.NotNull(formatFixtureLabel)

        let wireLocked : TacticalFixtureSnapshotDto =
            { Id = "breach-farm-wire"
              Kind = TacticalFixtureKind.WireFenceBreach
              Position = Vec3.create -14.0f 0.0f -12.0f
              Label = "West Flank Wire"
              State = TacticalFixtureStateKind.Locked
              RequiredTool = EntryToolKind.BoltCutters
              IsLocked = true
              IsOpen = false
              TimerRemainingSeconds = 0.0f }
        let doorLocked : TacticalFixtureSnapshotDto =
            { Id = "breach-farm-barn-door"
              Kind = TacticalFixtureKind.LockedDoorBreach
              Position = Vec3.create 8.5f 0.0f -13.2f
              Label = "Barn Door"
              State = TacticalFixtureStateKind.Locked
              RequiredTool = EntryToolKind.PryBar
              IsLocked = true
              IsOpen = false
              TimerRemainingSeconds = 0.0f }
        let wireOpen = { wireLocked with State = TacticalFixtureStateKind.Open; IsLocked = false; IsOpen = true }
        let doorOpen = { doorLocked with State = TacticalFixtureStateKind.Open; IsLocked = false; IsOpen = true }

        Assert.True(shouldDisplayFixture.Invoke(null, [| box wireLocked |]) :?> bool)
        Assert.True(shouldDisplayFixture.Invoke(null, [| box doorLocked |]) :?> bool)
        Assert.False(shouldDisplayFixture.Invoke(null, [| box wireOpen |]) :?> bool)
        Assert.False(shouldDisplayFixture.Invoke(null, [| box doorOpen |]) :?> bool)

        Assert.Contains("[CUT WIRE]", formatFixtureLabel.Invoke(null, [| box wireLocked |]) :?> string)
        Assert.Contains("[PRY DOOR]", formatFixtureLabel.Invoke(null, [| box doorLocked |]) :?> string)

        // AC-4: TacticalHud BREACHING progress, BRCH roster tag, and covert SupplyKind labels
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let formatSearch = hudType.GetMethod("FormatSearchProgressText", publicStatic)
        let formatRosterRow = hudType.GetMethod("FormatSquadRosterRowText", publicStatic)
        let formatHudSupply = hudType.GetMethod("FormatSupplyKindLabel", publicStatic)
        let formatHudBundleSummary = hudType.GetMethod("FormatSupplyBundleSummary", publicStatic)
        Assert.NotNull(formatSearch)
        Assert.NotNull(formatRosterRow)
        Assert.NotNull(formatHudSupply)
        Assert.NotNull(formatHudBundleSummary)

        let baseSnap = Interop.ToSnapshot (Operation.beginRaid (Operation.createNew ()))
        let breachingSoldier =
            { baseSnap.Soldiers.[0] with
                OrderKind = OrderKind.Interact
                InteractTargetId = "breach-farm-wire"
                IsSearching = false
                IsRigging = false
                IsBreaching = true
                ActiveInteractionNodeId = "breach-farm-wire"
                InteractionRemainingSeconds = 1.4f
                InteractionDurationSeconds = 2.0f }

        let progressText = formatSearch.Invoke(null, [| box breachingSoldier |]) :?> string
        Assert.Contains("BREACHING", progressText)
        let rosterRowText = formatRosterRow.Invoke(null, [| box breachingSoldier; box true; box "soldier-1" |]) :?> string
        Assert.Contains("BRCH", rosterRowText)

        let expectedSupplyLabels =
            [ SupplyKind.Ammo22Lr, ".22 LR"
              SupplyKind.Ammo9mm, "9mm"
              SupplyKind.SmokeGrenades, "SMOKE"
              SupplyKind.ThermiteCharges, "THERMITE"
              SupplyKind.DelayPe8Charges, "PE8"
              SupplyKind.ClaymoreMines, "CLAYMORE" ]

        for (kind, expectedText) in expectedSupplyLabels do
            let hudLabel = formatHudSupply.Invoke(null, [| box kind |]) :?> string
            Assert.Equal(expectedText, hudLabel)

        let covertBundles =
            expectedSupplyLabels
            |> List.map (fun (k, _) ->
                { Kind = k
                  Quantity = 1
                  WeightClass = if Logistics.isHeavy k then SupplyWeightClass.Heavy else SupplyWeightClass.Light })
            |> List.toArray
        let summaryText = formatHudBundleSummary.Invoke(null, [| box covertBundles |]) :?> string
        for (_, expectedText) in expectedSupplyLabels do
            Assert.Contains(expectedText, summaryText)

        // AC-4: HideoutScreenController covert SupplyKind formatting & SiteLootIntelText
        let hideoutType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let formatHideoutSupply = hideoutType.GetMethod("FormatSupplyKindLabel", publicStatic)
        let formatSiteLoot = hideoutType.GetMethod("FormatSiteLootIntelText", publicStatic)
        Assert.NotNull(formatHideoutSupply)
        Assert.NotNull(formatSiteLoot)

        for (kind, expectedText) in expectedSupplyLabels do
            let hideoutLabel = formatHideoutSupply.Invoke(null, [| box kind |]) :?> string
            Assert.Equal(expectedText, hideoutLabel)

        let opSnap = Interop.ToOperationSnapshot (Operation.createNew ())
        let farmIntelText = formatSiteLoot.Invoke(null, [| box opSnap |]) :?> string
        Assert.Contains(".22 LR", farmIntelText)
        Assert.Contains("SMOKE", farmIntelText)
        Assert.Contains("CLAYMORE", farmIntelText)

        let relayOpSnap = Interop.ToOperationSnapshot (Operation.selectTargetSite RoadsideRelay (Operation.createNew ()))
        let relayIntelText = formatSiteLoot.Invoke(null, [| box relayOpSnap |]) :?> string
        Assert.Contains("9mm", relayIntelText)
        Assert.Contains("THERMITE", relayIntelText)
        Assert.Contains("PE8", relayIntelText)

        // Runtime BreachOpened hooks on RaidSceneAssembler, FogOfWarRenderer, SimulationHost
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)
        let simHostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        Assert.NotNull(assemblerType.GetMethod("TryOpenBreachObstacle", publicInstance))
        Assert.NotNull(fogType.GetMethod("InvalidateStaticObstacles", publicInstance))
        Assert.NotNull(simHostType.GetEvent("BreachOpened"))
        let simHostText = File.ReadAllText(Path.Combine(scriptsDir, "CoreBridge", "SimulationHost.cs"))
        Assert.Contains("TryOpenBreachObstacle", simHostText)
        Assert.Contains("InvalidateStaticObstacles", simHostText)
        Assert.Contains("BakeNavigationMesh(false)", File.ReadAllText(Path.Combine(scriptsDir, "World", "RaidSceneAssembler.cs")))
    )

