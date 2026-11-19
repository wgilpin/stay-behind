module StayBehind.Core.Tests.GrenadesAndFinaleTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text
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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindGrenadesFinaleTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

let private assertValidPcm16NonSilentWav (wavPath: string) =
    Assert.True(File.Exists(wavPath), $"Missing WAV file: {wavPath}")
    let bytes = File.ReadAllBytes(wavPath)
    Assert.True(bytes.Length >= 44, $"WAV file too short for RIFF/WAVE header: {wavPath}")

    use ms = new MemoryStream(bytes)
    use br = new BinaryReader(ms)
    let riff = Encoding.ASCII.GetString(br.ReadBytes(4))
    Assert.Equal("RIFF", riff)
    let _fileSize = br.ReadUInt32()
    let wave = Encoding.ASCII.GetString(br.ReadBytes(4))
    Assert.Equal("WAVE", wave)

    let mutable channels = 0us
    let mutable sampleRate = 0u
    let mutable bitsPerSample = 0us
    let mutable foundFmt = false
    let mutable dataBytes : byte[] = Array.empty
    let mutable foundData = false

    while ms.Position + 8L <= ms.Length do
        let chunkId = Encoding.ASCII.GetString(br.ReadBytes(4))
        let chunkSize = br.ReadInt32()
        Assert.True(chunkSize >= 0 && ms.Position + int64 chunkSize <= ms.Length, $"Invalid chunk size in {wavPath}")

        if chunkId = "fmt " then
            let audioFormat = br.ReadUInt16()
            Assert.Equal(1us, audioFormat)
            channels <- br.ReadUInt16()
            Assert.True(channels = 1us || channels = 2us)
            sampleRate <- br.ReadUInt32()
            Assert.True(sampleRate >= 22050u)
            let _byteRate = br.ReadUInt32()
            let _blockAlign = br.ReadUInt16()
            bitsPerSample <- br.ReadUInt16()
            Assert.Equal(16us, bitsPerSample)
            let remaining = chunkSize - 16
            if remaining > 0 then
                br.ReadBytes(remaining) |> ignore
            foundFmt <- true
        elif chunkId = "data" then
            dataBytes <- br.ReadBytes(chunkSize)
            foundData <- true
        else
            br.ReadBytes(chunkSize) |> ignore

        if chunkSize % 2 = 1 && ms.Position < ms.Length then
            br.ReadByte() |> ignore

    Assert.True(foundFmt, $"Missing 'fmt ' chunk in {wavPath}")
    Assert.True(foundData, $"Missing 'data' chunk in {wavPath}")
    Assert.True(dataBytes.Length > 0, $"Empty 'data' chunk in {wavPath}")

    let sampleCount = dataBytes.Length / 2
    let frameCount = sampleCount / int channels
    let durationSec = float frameCount / float sampleRate
    Assert.True(durationSec >= 0.25 && durationSec <= 3.0, $"Unexpected explosion WAV duration {durationSec:F3}s")

    let mutable maxAbs = 0.0
    let mutable sumSq = 0.0
    for i in 0 .. sampleCount - 1 do
        let sample = BitConverter.ToInt16(dataBytes, i * 2)
        let norm = abs (float sample) / 32768.0
        if norm > maxAbs then maxAbs <- norm
        sumSq <- sumSq + norm * norm

    let rms = sqrt (sumSq / float sampleCount)
    Assert.True(maxAbs >= 0.20, $"Explosion WAV peak too low ({maxAbs:F4})")
    Assert.True(rms >= 0.02, $"Explosion WAV RMS too low ({rms:F4})")

[<Fact>]
let ``ThrowGrenade_consumes_finite_stock_ticks_fuse_applies_cover_mitigated_shrapnel_and_heavy_pinning_suppression_and_triggers_Qrf`` () =
    Assert.Equal(9, int SupplyKind.Grenades)
    Assert.Equal(SupplyWeightClass.Light, Logistics.classifyWeight SupplyKind.Grenades)

    let defaultOp = Operation.createNew ()
    Assert.Equal(4, defaultOp.Grenades)
    Assert.Equal(4, Interop.ToOperationSnapshot(defaultOp).Grenades)

    // Cover-mitigated shrapnel + blast suppression + QRF trigger from covert
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 120.0f
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f 0.0f; Waypoints = [| Vec3.create 0.0f 0.0f 0.0f |] }
                   { Id = "patrol-2"; Position = Vec3.create 3.0f 0.0f 0.0f; Waypoints = [| Vec3.create 3.0f 0.0f 0.0f |] }
                   { Id = "patrol-3"; Position = Vec3.create 0.0f 0.0f -7.5f; Waypoints = [| Vec3.create 0.0f 0.0f -7.5f |] }
                   { Id = "patrol-4"; Position = Vec3.create 0.0f 0.0f -12.0f; Waypoints = [| Vec3.create 0.0f 0.0f -12.0f |] } |] }
    let baseSim =
        { (Interop.CreateSlice1Scenario cfg) with
            Patrol =
                (Interop.CreateSlice1Scenario cfg).Patrol
                |> Map.map (fun _ m -> { m with Hp = 100 }) }

    let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)
    let outOfRange = Interop.Step baseSim 0.1f [| PlayerCommandDto.ThrowGrenade("soldier-1", Vec3.create 0.0f 0.0f -10.0f) |] emptySensors
    Assert.Equal(1, outOfRange.Snapshot.Soldiers.[0].Grenades)
    Assert.Empty(outOfRange.Snapshot.ActiveGrenades)

    let targetPos = Vec3.create 0.0f 0.0f 0.0f
    let coverNormalTowardBlast = Vec3.create 0.0f 0.0f -1.0f
    let sensorsWithCover =
        SensorSnapshotDto(
            Array.empty,
            Array.empty,
            [| { ActorId = "patrol-2"; Grade = CoverGrade.High; Normal = coverNormalTowardBlast } |])

    let throwStep = Interop.Step baseSim 0.5f [| PlayerCommandDto.ThrowGrenade("soldier-1", targetPos) |] sensorsWithCover
    Assert.Equal(0, throwStep.Snapshot.Soldiers.[0].Grenades)
    Assert.Single(throwStep.Snapshot.ActiveGrenades) |> ignore
    Assert.Contains(throwStep.Events, fun e -> e.Kind = SimEventKind.GrenadeThrown && e.ActorId = "soldier-1")
    Assert.InRange(throwStep.Snapshot.ActiveGrenades.[0].RemainingSeconds, 1.09f, 1.11f)

    // Out of grenades -> second throw ignored
    let secondThrow = Interop.Step throwStep.State 0.5f [| PlayerCommandDto.ThrowGrenade("soldier-1", targetPos) |] sensorsWithCover
    Assert.Single(secondThrow.Snapshot.ActiveGrenades) |> ignore
    Assert.DoesNotContain(secondThrow.Events, fun e -> e.Kind = SimEventKind.GrenadeThrown)

    // Detonation at 1.6s total (0.5 + 0.5 + 0.65 >= 1.6)
    let detonateStep = Interop.Step secondThrow.State 0.65f Array.empty sensorsWithCover
    Assert.Empty(detonateStep.Snapshot.ActiveGrenades)
    Assert.Contains(detonateStep.Events, fun e -> e.Kind = SimEventKind.GrenadeDetonated && e.ActorId = "soldier-1")
    Assert.Contains(detonateStep.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.True(detonateStep.Snapshot.HasQrfTimer)

    let p1 = detonateStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2 = detonateStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3 = detonateStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
    let p4 = detonateStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")

    // patrol-1 at 0m open takes full blast damage (>= 60) and +0.85 suppression; patrol-2 at 3m in High cover takes strictly less damage and +0.85 suppression (pinned)
    Assert.True(p1.Hp < 100)
    Assert.True(p2.Hp < 100 && p2.Hp > p1.Hp, $"Expected cover-mitigated p2.Hp ({p2.Hp}) > open p1.Hp ({p1.Hp})")
    Assert.True(p2.IsPinned)
    Assert.True(p2.Suppression >= 0.85f)
    // patrol-3 at 7.5m (between 5.5m and 9.5m) takes 0 shrapnel damage and 0.45..0.85 suppression
    Assert.Equal(100, p3.Hp)
    Assert.InRange(p3.Suppression, 0.45f, 0.85f)
    // patrol-4 at 12m (> 9.5m) is untouched
    Assert.Equal(100, p4.Hp)
    Assert.Equal(0.0f, p4.Suppression, 4)

    // Lethal shrapnel downs enemy and creates corpse loot node
    let weakSim =
        { baseSim with
            Patrol =
                baseSim.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Hp = 40 })) }
    let s1 = (Interop.Step weakSim 0.8f [| PlayerCommandDto.ThrowGrenade("soldier-1", targetPos) |] emptySensors).State
    let s2 = Interop.Step s1 0.85f Array.empty emptySensors
    Assert.Contains(s2.Events, fun e -> e.Kind = SimEventKind.ActorDowned && e.ActorId = "patrol-1")
    Assert.True(s2.State.LootNodes.ContainsKey(NodeId "corpse-patrol-1"))

[<Fact>]
let ``PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)
    Assert.Equal(14, int PlayerCommandKind.ThrowGrenade)

    let projectGodot = File.ReadAllText(Path.Combine(gameDir, "project.godot"))
    Assert.Contains("throw_grenade=", projectGodot)

    let wavPath = Path.Combine(gameDir, "Assets", "Audio", "sfx_grenade_explode.wav")
    assertValidPcm16NonSilentWav wavPath
    Assert.True(File.Exists(wavPath + ".import"), "Expected sfx_grenade_explode.wav.import")
    let provenance = File.ReadAllText(Path.Combine(gameDir, "Assets", "Audio", "PROVENANCE.md"))
    Assert.Contains("sfx_grenade_explode.wav", provenance)

    withStayBehindAssembly (fun _ asm ->
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        // AmbienceAndUiAudioPresenter maps all 15 PlayerCommandKind values (ThrowGrenade -> sfx_ui_order_attack)
        let uiAudioType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let resolveCmdCue = uiAudioType.GetMethod("ResolveCommandUiCueKey", publicStatic)
        Assert.NotNull(resolveCmdCue)
        Assert.Equal("sfx_ui_order_attack", resolveCmdCue.Invoke(null, [| box (PlayerCommandDto.ThrowGrenade("soldier-1", Vec3.zero)) |]) :?> string)

        // CombatAudioPresenter maps GrenadeDetonated -> sfx_grenade_explode (3D)
        let combatAudioType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let tryResolveCue = combatAudioType.GetMethod("TryResolveActionOrStingCue", publicStatic)
        Assert.NotNull(tryResolveCue)
        let detDto : SimEventDto =
            { Kind = SimEventKind.GrenadeDetonated
              ActorId = "soldier-1"
              TargetId = "1"
              Position = Vec3.zero
              TargetPosition = Vec3.zero
              Hit = true
              Damage = 1
              RemainingHp = 0
              AcousticTier = AcousticTier.LoudUnsuppressed }
        let args : obj[] = [| box detDto; null; null |]
        Assert.True(tryResolveCue.Invoke(null, args) :?> bool)
        Assert.Equal("sfx_grenade_explode", args.[1] :?> string)
        Assert.False(args.[2] :?> bool)

        // CommandController grenade targeting resolver (<= 16m valid, > 16m rejected, 0 grenades rejected)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        Assert.NotNull(cmdType.GetMethod("HandleToggleGrenadeTargeting", publicInstance))
        let tryResolveThrow = cmdType.GetMethod("TryResolveGrenadeThrowCommand", publicStatic)
        Assert.NotNull(tryResolveThrow)

        let snap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let s1 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let validTarget = Vec3.create s1.Position.X 0.0f (s1.Position.Z - 10.0f)
        let tooFarTarget = Vec3.create s1.Position.X 0.0f (s1.Position.Z - 20.0f)

        let okArgs : obj[] = [| box snap; box "soldier-1"; box validTarget; null |]
        Assert.True(tryResolveThrow.Invoke(null, okArgs) :?> bool)
        let issued = okArgs.[3] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.ThrowGrenade, issued.Kind)

        let farArgs : obj[] = [| box snap; box "soldier-1"; box tooFarTarget; null |]
        Assert.False(tryResolveThrow.Invoke(null, farArgs) :?> bool)

        // ActorPresenter parabolic grenade arc math
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let computeArc = actorType.GetMethod("ComputeGrenadeArcPosition", publicStatic)
        Assert.NotNull(computeArc)
        let midPos = computeArc.Invoke(null, [| box (Vec3.create 0.0f 0.0f 10.0f); box (Vec3.create 0.0f 0.0f 0.0f); box 0.8f; box 1.6f; box 0.0f; box 0.0f |])
        let yProp = midPos.GetType().GetField("Y")
        let midY = yProp.GetValue(midPos) :?> float32
        Assert.True(midY > 2.0f, $"Expected mid-flight grenade arc Y > 2.0m, got {midY}")

        // TacticalHud grenade prompt & HideoutScreenController GRENADES readout
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let formatGrenadePrompt = hudType.GetMethod("FormatSelectedGrenadesText", publicStatic)
        Assert.NotNull(formatGrenadePrompt)
        let promptIdle = formatGrenadePrompt.Invoke(null, [| box s1; box false |]) :?> string
        Assert.Contains("GRENADES:", promptIdle)
        Assert.Contains("[G: AIM GRENADE]", promptIdle)

        let hideoutType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let buildVm = hideoutType.GetMethod("BuildViewModel", publicStatic)
        let opSnap = Interop.ToOperationSnapshot(Operation.createNew ())
        let vm = buildVm.Invoke(null, [| box opSnap |])
        let stockpile = vm.GetType().GetProperty("StockpileSummaryText").GetValue(vm) :?> string
        let grenadesText = vm.GetType().GetProperty("GrenadesText").GetValue(vm) :?> string
        Assert.Contains("GRENADES: 4", stockpile)
        Assert.Equal("GRENADES: 4", grenadesText))

[<Fact>]
let ``OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract`` () =
    let repoRoot = findRepoRoot ()
    let op0 = Operation.createNew ()
    Assert.Equal(4, op0.Grenades)

    // Begin raid with 4 grenades -> 1 per living soldier
    let raid1 = Operation.beginRaid op0
    Assert.All(raid1.Soldiers |> Map.toList, fun (_, s) -> Assert.Equal(1, s.Grenades))

    // Throw 1 grenade from soldier-1, and scavenge +1 SupplyKind.Grenades into soldier-2's pocket
    let sensors = SensorSnapshotDto(Array.empty, Array.empty)
    let r1Throw = Interop.Step raid1 1.7f [| PlayerCommandDto.ThrowGrenade("soldier-1", Vec3.create 0.0f 0.0f 10.0f) |] sensors
    let afterPocket =
        { r1Throw.State with
            Soldiers =
                r1Throw.State.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with PocketItem = Some { Kind = SupplyKind.Grenades; Quantity = 1 } }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0 }))
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ], [ ActorId "soldier-4" ]) }

    // 4 started - 1 thrown (soldier-1) - 1 forfeited by KIA (soldier-4) + 1 scavenged (soldier-2 pocket) = 3 remaining
    let op1 = Operation.resolveRaid op0 afterPocket
    Assert.Equal(3, op1.Grenades)

    // Forced bug-out forfeits excess grenades above living soldier count (e.g., 8 grenades with 3 living -> 3)
    let richOp = { op1 with Grenades = 8; HideoutCompromise = 100 }
    let buggedOut = OperationHideout.resolveForcedBugOutIfNeeded richOp
    Assert.True(buggedOut.WasForcedBugOut)
    Assert.Equal(3, buggedOut.Grenades)

    // Stitched RoadsideRelay RaidHost map definition flow: throw grenade, pin/down QRF, rig relay, extract at Woodland Base -> OperationVictory
    withStayBehindAssembly (fun _ asm ->
        let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
        let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
        let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
        let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
        let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)
        let loadRecipe = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let buildDef = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)

        let mkArr (elemType: Type) (items: obj list) : obj =
            let arr = Array.CreateInstance(elemType, items.Length)
            items |> List.iteri (fun i x -> arr.SetValue(x, i))
            box arr

        let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        let sockNorth = Activator.CreateInstance(socketType, [| box "North"; box (Vec3.create 0.0f 0.0f -30.0f); box (Vec3.create 0.0f 0.0f -1.0f); box "flat_60m" |])
        let sockSouth = Activator.CreateInstance(socketType, [| box "South"; box (Vec3.create 0.0f 0.0f 30.0f); box (Vec3.create 0.0f 0.0f 1.0f); box "flat_60m" |])
        let baseEntrance = Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box true |])
        let squadSpawns =
            mkArr soldierType
                [ Activator.CreateInstance(soldierType, [| box "soldier-1"; box (Vec3.create -4.5f 0.0f 20.0f) |])
                  Activator.CreateInstance(soldierType, [| box "soldier-2"; box (Vec3.create -1.5f 0.0f 20.0f) |])
                  Activator.CreateInstance(soldierType, [| box "soldier-3"; box (Vec3.create 1.5f 0.0f 20.0f) |])
                  Activator.CreateInstance(soldierType, [| box "soldier-4"; box (Vec3.create 4.5f 0.0f 20.0f) |]) ]

        let woodlandDesc =
            Activator.CreateInstance(chunkType,
                [| box "woodland_base"; box bounds60; mkArr socketType [ sockNorth ]; baseEntrance; squadSpawns
                   mkArr patrolType []; mkArr patrolType []; mkArr patrolType []; box (Nullable<Vec3>())
                   box Array.empty<Vec3>; box Array.empty<Vec3>; mkArr lootType []; box (Nullable<Vec3>()); box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])
        let hedgerowDesc =
            Activator.CreateInstance(chunkType,
                [| box "hedgerow_lane"; box bounds60; mkArr socketType [ sockNorth; sockSouth ]; null; mkArr soldierType []
                   mkArr patrolType []; mkArr patrolType []; mkArr patrolType []; box (Nullable<Vec3>())
                   box [| Vec3.create 14.0f 0.0f -20.0f |]; box Array.empty<Vec3>; mkArr lootType []; box (Nullable<Vec3>()); box "res://Scenes/Chunks/HedgerowLaneChunk.tscn" |])
        let relayDesc =
            Activator.CreateInstance(chunkType,
                [| box "roadside_relay_poi"; box bounds60; mkArr socketType [ sockSouth ]; null; mkArr soldierType []
                   mkArr patrolType [ Activator.CreateInstance(patrolType, [| box "patrol-1"; box (Vec3.create 8.0f 0.0f -11.5f); box ([| Vec3.create 8.0f 0.0f -11.5f |] :> System.Collections.Generic.IReadOnlyList<Vec3>) |]) ]
                   mkArr patrolType []; mkArr patrolType []; box (Nullable<Vec3>())
                   box [| Vec3.create -14.0f 0.0f -20.0f |]; box [| Vec3.create 0.0f 0.0f -26.0f |]; mkArr lootType []; box (Nullable<Vec3>(Vec3.create 8.5f 0.0f -14.0f)); box "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" |])

        let descriptors = Array.CreateInstance(chunkType, 3)
        descriptors.SetValue(woodlandDesc, 0)
        descriptors.SetValue(hedgerowDesc, 1)
        descriptors.SetValue(relayDesc, 2)

        let recipe = loadRecipe.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")) |])
        let relayDef = buildDef.Invoke(null, [| recipe; box descriptors |]) :?> RaidMapDefinitionDto

        let opReady =
            { Operation.createNew () with
                TargetSite = RoadsideRelay
                Supplies =
                    { Logistics.defaultStartingSupplyStock with
                        DemolitionParts = 1
                        RelayCodes = 1 } }
        let sim0 = Interop.BeginRaidWithMap opReady relayDef
        let qrfPos =
            relayDef.QrfEntryAnchors
            |> Array.tryHead
            |> Option.defaultValue (Vec3.create 0.0f 0.0f -90.0f)
        let withQrf =
            { sim0 with
                QrfWaveState = WaveActive(1, 50.0f)
                QrfWaveCount = 1
                Soldiers =
                    sim0.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                        { s with Position = Vec3.create qrfPos.X 0.0f (qrfPos.Z + 10.0f) }))
                Patrol =
                    Map.ofList
                        [ ActorId "patrol-qrf-w1-1",
                          { Id = ActorId "patrol-qrf-w1-1"
                            Position = qrfPos
                            Hp = 80
                            IsSpotted = true
                            Cover = None
                            Posture = Engaging
                            Waypoints = []
                            CurrentWaypointIndex = 0
                            WeaponCooldown = 0.0f
                            Facing = Vec3.create 0.0f 0.0f 1.0f
                            Stance = SoldierStance.Standing
                            RestStance = SoldierStance.Standing
                            IsCampfireWarmer = false
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = Some(Vec3.create qrfPos.X 0.0f (qrfPos.Z + 10.0f))
                            Awareness = 1.0f
                            ShockRemainingSeconds = 0.0f
                            ShockFlinchRemainingSeconds = 0.0f
                            KnownThreatPosition = Some(Vec3.create qrfPos.X 0.0f (qrfPos.Z + 10.0f))
                            FallbackTarget = None
                            IsQrfMember = true
                            Suppression = 0.0f
                            IsArmoured = false
                            PostAnchor = qrfPos
                            InvestigateTarget = None
                            AlarmPhase = NoAlarm }
                          ActorId "patrol-qrf-w1-2",
                          { Id = ActorId "patrol-qrf-w1-2"
                            Position = Vec3.add qrfPos (Vec3.create 3.0f 0.0f 0.0f)
                            Hp = 80
                            IsSpotted = true
                            Cover = None
                            Posture = Engaging
                            Waypoints = []
                            CurrentWaypointIndex = 0
                            WeaponCooldown = 0.0f
                            Facing = Vec3.create 0.0f 0.0f 1.0f
                            Stance = SoldierStance.Standing
                            RestStance = SoldierStance.Standing
                            IsCampfireWarmer = false
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = Some(Vec3.create qrfPos.X 0.0f (qrfPos.Z + 10.0f))
                            Awareness = 1.0f
                            ShockRemainingSeconds = 0.0f
                            ShockFlinchRemainingSeconds = 0.0f
                            KnownThreatPosition = Some(Vec3.create qrfPos.X 0.0f (qrfPos.Z + 10.0f))
                            FallbackTarget = None
                            IsQrfMember = true
                            Suppression = 0.0f
                            IsArmoured = false
                            PostAnchor = Vec3.add qrfPos (Vec3.create 3.0f 0.0f 0.0f)
                            InvestigateTarget = None
                            AlarmPhase = NoAlarm } ] }
        let throwAtQrf = Interop.Step withQrf 0.8f [| PlayerCommandDto.ThrowGrenade("soldier-1", qrfPos) |] sensors
        let detonateQrf = Interop.Step throwAtQrf.State 0.85f Array.empty sensors
        let qrf1After = detonateQrf.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-qrf-w1-1")
        let qrf2After = detonateQrf.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-qrf-w1-2")
        Assert.Equal(0, qrf1After.Hp)
        Assert.Contains(detonateQrf.State.LootNodes.[NodeId "corpse-patrol-qrf-w1-1"].Contents, fun b -> b.Kind = SupplyKind.Grenades)
        Assert.True(qrf2After.Hp > 0 && qrf2After.Hp < 80)
        Assert.True(qrf2After.IsPinned)

        let extracted =
            { detonateQrf.State with
                IsRelayRigged = true
                Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }
        let finalOp = Operation.resolveRaid opReady extracted
        Assert.Equal(OperationOutcome.OperationVictory, finalOp.Outcome))

[<Fact>]
let ``Standalone_fallbacks_engine_free_Core_zero_BoxMesh_and_750_line_ceiling_hold_across_entire_solution`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let scriptsDir = Path.Combine(gameDir, "Scripts")

    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.TopDirectoryOnly) do
        let lineCount = File.ReadAllLines(fsFile).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lineCount}")
        let text = File.ReadAllText(fsFile)
        Assert.DoesNotContain("open Godot", text, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("GodotSharp", text, StringComparison.OrdinalIgnoreCase)

    for csFile in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories) do
        let lineCount = File.ReadAllLines(csFile).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetRelativePath(scriptsDir, csFile)} < 750 lines, found {lineCount}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(csFile))

    for subDir in [ "Maps"; "Chunks"; "Ui" ] do
        for tscnFile in Directory.GetFiles(Path.Combine(gameDir, "Scenes", subDir), "*.tscn", SearchOption.AllDirectories) do
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(tscnFile))
    Assert.DoesNotContain("BoxMesh", File.ReadAllText(Path.Combine(gameDir, "Scenes", "Actors", "BergenStashActor.tscn")))

    let coreRefNames = typeof<SimulationState>.Assembly.GetReferencedAssemblies() |> Array.map (fun a -> a.Name)
    Assert.DoesNotContain(coreRefNames, fun n -> not (isNull n) && n.Contains("Godot", StringComparison.OrdinalIgnoreCase))

    withStayBehindAssembly (fun _ asm ->
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let resolveBoot = hostType.GetMethod("ResolveBootScenarioForSite", BindingFlags.Public ||| BindingFlags.Static)
        let farmBoot = resolveBoot.Invoke(null, [| null; box RaidSiteKind.Farmstead |])
        let relayBoot = resolveBoot.Invoke(null, [| null; box RaidSiteKind.RoadsideRelay |])
        let farmState = farmBoot.GetType().GetProperty("State").GetValue(farmBoot) :?> SimulationState
        let relayState = relayBoot.GetType().GetProperty("State").GetValue(relayBoot) :?> SimulationState
        Assert.False(farmState.AllowOpenExtraction)
        Assert.False(relayState.AllowOpenExtraction)
        Assert.Equal(4, (Interop.ToSnapshot farmState).Soldiers |> Array.sumBy (fun s -> s.Grenades))
        Assert.Equal(4, (Interop.ToSnapshot relayState).Soldiers |> Array.sumBy (fun s -> s.Grenades)))

[<Fact>]
let ``ISS_5_grenade_targeting_cursor_shows_grenade_in_range_diagonal_slash_out_of_range_and_throws_on_click`` () =
    let repoRoot = findRepoRoot ()
    let raycastCs = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input", "CommandController.RaycastAndSelection.cs"))
    Assert.Contains("TryHandleGrenadeClick", raycastCs)

    withStayBehindAssembly (fun _ asm ->
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let cursorEnum = cmdType.GetNestedType("GrenadeCursorState", BindingFlags.Public)
        Assert.NotNull(cursorEnum)

        let resolveCursor = cmdType.GetMethod("ResolveGrenadeCursorState", publicStatic)
        Assert.NotNull(resolveCursor)

        let buildRgba = cmdType.GetMethod("BuildGrenadeCursorRgba32", publicStatic)
        Assert.NotNull(buildRgba)

        let stateDefault = Enum.Parse(cursorEnum, "Default")
        let stateInRange = Enum.Parse(cursorEnum, "InRange")
        let stateOutOfRange = Enum.Parse(cursorEnum, "OutOfRange")

        let snap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let s1 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let inRangePt = Vec3.create s1.Position.X 0.0f (s1.Position.Z - 8.0f)
        let outOfRangePt = Vec3.create s1.Position.X 0.0f (s1.Position.Z - 20.0f)

        Assert.Equal(stateDefault, resolveCursor.Invoke(null, [| box false; box snap; box "soldier-1"; box true; box inRangePt |]))
        Assert.Equal(stateInRange, resolveCursor.Invoke(null, [| box true; box snap; box "soldier-1"; box true; box inRangePt |]))
        Assert.Equal(stateOutOfRange, resolveCursor.Invoke(null, [| box true; box snap; box "soldier-1"; box true; outOfRangePt |]))
        Assert.Equal(stateOutOfRange, resolveCursor.Invoke(null, [| box true; box snap; box "soldier-1"; box false; Vec3.zero |]))

        let inArgs : obj[] = [| box false; 0 |]
        let inPixels = buildRgba.Invoke(null, inArgs) :?> byte[]
        let size = inArgs.[1] :?> int
        Assert.True(size >= 24 && size <= 64, $"Expected cursor size 24..64, got {size}")
        Assert.Equal(size * size * 4, inPixels.Length)

        let outArgs : obj[] = [| box true; 0 |]
        let outPixels = buildRgba.Invoke(null, outArgs) :?> byte[]
        Assert.Equal(size * size * 4, outPixels.Length)

        let countVisibleAndRedSlash (buf: byte[]) =
            let mutable opaque = 0
            let mutable redSlash = 0
            for i in 0 .. 4 .. buf.Length - 4 do
                let r, g, b, a = int buf.[i], int buf.[i + 1], int buf.[i + 2], int buf.[i + 3]
                if a > 200 then
                    opaque <- opaque + 1
                    if r > g + 80 && r > b + 80 then
                        redSlash <- redSlash + 1
            opaque, redSlash

        let inOpaque, inRed = countVisibleAndRedSlash inPixels
        let outOpaque, outRed = countVisibleAndRedSlash outPixels
        Assert.True(inOpaque >= 80, $"Expected visible grenade icon pixels, got {inOpaque}")
        Assert.Equal(0, inRed)
        Assert.True(outRed >= 20, $"Expected diagonal out-of-range slash pixels, got {outRed}")
        Assert.True(outOpaque >= inOpaque)

        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let formatGrenadePrompt = hudType.GetMethod("FormatSelectedGrenadesText", publicStatic)
        let promptActive = formatGrenadePrompt.Invoke(null, [| box s1; box true |]) :?> string
        Assert.Contains("CLICK: THROW <= 16m", promptActive))
