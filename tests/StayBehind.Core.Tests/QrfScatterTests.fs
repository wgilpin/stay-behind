module StayBehind.Core.Tests.QrfScatterTests

open System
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

let private loadStayBehindAssembly (contextName: string) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    loadCtx, asm

let private buildFullSightlines (snap: SimulationSnapshotDto) =
    [| for s in snap.Soldiers do
           if s.Hp > 0 then
               for p in snap.Patrol do
                   if p.Hp > 0 && p.Posture <> PatrolPostureKind.EscapedOffMap then
                       let d = Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ p.Position)
                       yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d }
                       yield { ObserverId = p.Id; TargetId = s.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d } |]

[<Fact>]
let ``Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness`` () =
    // AC-1: Campaign raids start covert (EnableQrfTimer = true, QrfRemainingSeconds = None).
    let opRaid = Operation.beginRaid (Operation.createNew ())
    Assert.True(opRaid.EnableQrfTimer)
    Assert.Equal(None, opRaid.QrfRemainingSeconds)
    Assert.Equal(120.0f, opRaid.QrfTriggerDurationSeconds)

    let opSnap = Interop.ToSnapshot opRaid
    Assert.True(opSnap.IsQrfEnabled)
    Assert.False(opSnap.HasQrfTimer)
    Assert.Equal(0.0f, opSnap.QrfRemainingSeconds)

    // Covert ghost raid: move toward seeded shed container, cache bergens, search container, then extract without gunfire or detection.
    let shedPos =
        opRaid.LootNodes
        |> Map.toList
        |> List.head
        |> snd
        |> fun n -> n.Position
    let shedNodeId =
        opRaid.LootNodes
        |> Map.toList
        |> List.head
        |> fst

    let mutable ghostState =
        { opRaid with
            Patrol = Map.empty }

    // Cache bergens at spawn
    let cacheStep =
        Interop.Step
            ghostState
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1") |]
            (SensorSnapshotDto(Array.empty))
    ghostState <- cacheStep.State
    Assert.Equal(None, ghostState.QrfRemainingSeconds)
    Assert.False(cacheStep.Snapshot.HasQrfTimer)

    // Move soldier-1 to shed container and complete timed search
    let mutable ticks = 0
    while (Interop.ToSnapshot ghostState).LootNodes |> Array.exists (fun n -> n.Id = NodeId.value shedNodeId && n.Contents.Length > 0) && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot ghostState
        let s1 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let steer =
            let d = Vec3.flattenXZ (Vec3.sub shedPos s1.Position)
            if Vec3.length d > 0.2f then Vec3.normalize d else Vec3.zero
        let cmds =
            if ticks = 1 then [| PlayerCommandDto.Interact("soldier-1", NodeId.value shedNodeId) |] else Array.empty
        let step = Interop.Step ghostState 0.5f cmds (SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = steer } |]))
        ghostState <- step.State
        Assert.Equal(None, ghostState.QrfRemainingSeconds)
        Assert.False(step.Snapshot.HasQrfTimer)
        Assert.Empty(step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered))

    // Extract squad cleanly at cached bergens
    ticks <- 0
    while ghostState.Outcome = InProgress && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot ghostState
        let cachePos = snap.BergenCachePosition
        let steers =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       let d = Vec3.flattenXZ (Vec3.sub cachePos s.Position)
                       let steer = if Vec3.lengthSq d > 1e-6f then Vec3.normalize d else Vec3.zero
                       yield { ActorId = s.Id; Steer = steer } |]
        let cmds = if ticks = 1 then [| PlayerCommandDto.ExtractSquad() |] else Array.empty
        let step = Interop.Step ghostState 0.5f cmds (SensorSnapshotDto(steers))
        ghostState <- step.State
        Assert.Equal(None, ghostState.QrfRemainingSeconds)
        Assert.False(step.Snapshot.HasQrfTimer)
        Assert.Empty(step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered))

    Assert.Equal(MissionOutcomeKind.Victory, (Interop.ToSnapshot ghostState).Outcome)

    // AC-2a: First ShotFired initializes QrfRemainingSeconds (clamped 75..120s), emits QrfTriggered once, then ticks down.
    let baseCfg = Interop.DefaultSlice1Config()
    let shotCfg : Slice1ScenarioConfigDto =
        { baseCfg with
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 95.0f
            AllowOpenExtraction = true
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = [| Vec3.create 0.0f 0.0f -8.0f |] } |] }

    let shotRaid0 = Interop.CreateSlice1Scenario shotCfg
    Assert.Equal(None, shotRaid0.QrfRemainingSeconds)

    let shotSight = buildFullSightlines (Interop.ToSnapshot shotRaid0)
    let shotStep1 =
        Interop.Step
            shotRaid0
            0.5f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(Array.empty, shotSight))

    Assert.Contains(shotStep1.Events, fun e -> e.Kind = SimEventKind.ShotFired)
    let triggeredEvs = shotStep1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered)
    Assert.Single(triggeredEvs) |> ignore
    Assert.Equal(95, triggeredEvs.[0].Damage)
    Assert.Equal(Some 95.0f, shotStep1.State.QrfRemainingSeconds)
    Assert.True(shotStep1.Snapshot.HasQrfTimer)
    Assert.Equal(95.0f, shotStep1.Snapshot.QrfRemainingSeconds)

    let shotStep2 =
        Interop.Step
            shotStep1.State
            1.5f
            Array.empty
            (SensorSnapshotDto(Array.empty))

    Assert.Empty(shotStep2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered))
    Assert.Equal(Some 93.5f, shotStep2.State.QrfRemainingSeconds)
    Assert.Equal(93.5f, shotStep2.Snapshot.QrfRemainingSeconds)

    // Duration clamping: < 75s clamps to 75s, > 120s clamps to 120s.
    let lowClampState = Interop.CreateSlice1Scenario { shotCfg with QrfTriggerDurationSeconds = 40.0f }
    let lowClampStep =
        Interop.Step lowClampState 0.5f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (SensorSnapshotDto(Array.empty, shotSight))
    Assert.Equal(Some 75.0f, lowClampStep.State.QrfRemainingSeconds)

    let highClampState = Interop.CreateSlice1Scenario { shotCfg with QrfTriggerDurationSeconds = 200.0f }
    let highClampStep =
        Interop.Step highClampState 0.5f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (SensorSnapshotDto(Array.empty, shotSight))
    Assert.Equal(Some 120.0f, highClampStep.State.QrfRemainingSeconds)

    // AC-2b: Confirmed visual contact (living patrol reaching Awareness >= 1.0 / Engaging) triggers QRF even with zero shots fired.
    let detectCfg : Slice1ScenarioConfigDto =
        { baseCfg with
            EnableQrfTimer = true
            QrfTriggerDurationSeconds = 120.0f
            AllowOpenExtraction = true
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            WeaponRange = 3.0f
            Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -2.0f } |]
            Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = [| Vec3.create 0.0f 0.0f -8.0f |] } |] }

    let mutable detectState = Interop.CreateSlice1Scenario detectCfg
    let mutable detectTriggeredCount = 0
    let mutable detectTicks = 0
    while detectState.QrfRemainingSeconds.IsNone && detectTicks < 20 do
        detectTicks <- detectTicks + 1
        let snap = Interop.ToSnapshot detectState
        let step = Interop.Step detectState 0.5f Array.empty (SensorSnapshotDto(Array.empty, buildFullSightlines snap))
        Assert.Empty(step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))
        detectTriggeredCount <- detectTriggeredCount + (step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered) |> Array.length)
        detectState <- step.State

    Assert.Equal(1, detectTriggeredCount)
    Assert.Equal(Some 120.0f, detectState.QrfRemainingSeconds)

    // Downed or escaped patrol members with Awareness >= 1.0 must NOT trigger QRF.
    let deadAlertedState =
        { (Interop.CreateSlice1Scenario detectCfg) with
            Patrol =
                detectState.Patrol
                |> Map.map (fun _ m -> { m with Hp = 0; Awareness = 1.0f; Posture = Engaging }) }
    let deadStep = Interop.Step deadAlertedState 0.5f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(None, deadStep.State.QrfRemainingSeconds)
    Assert.Empty(deadStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered))

[<Fact>]
let ``Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties`` () =
    // AC-3 precedence: Victory / RetreatedMapEdge / Defeat on the exact 0:00 tick beat ScatteredByQrf.
    let baseOp = Operation.createNewWithSeed 77u
    let ruEquippedOp =
        { baseOp with
            Supplies = { baseOp.Supplies with Rifles545 = 1; Ammo545 = 60 }
            Roster =
                baseOp.Roster
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 })) }
    let raidBase = Operation.beginRaid ruEquippedOp

    // 1. Extraction victory on the exact tick QrfRemainingSeconds hits 0.0 -> Victory wins.
    let extractAtZeroState =
        { raidBase with
            QrfRemainingSeconds = Some 0.5f
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 20.0f)
            Patrol = Map.empty
            Soldiers =
                raidBase.Soldiers
                |> Map.map (fun _ s -> { s with Position = Vec3.create 0.0f 0.0f 20.0f; CarryingBergen = false }) }
    let extractWinStep =
        Interop.Step extractAtZeroState 0.5f [| PlayerCommandDto.ExtractSquad() |] (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Victory, extractWinStep.Snapshot.Outcome)
    Assert.Empty(extractWinStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))

    // 2. Map-edge retreat on the exact tick QrfRemainingSeconds hits 0.0 -> RetreatedMapEdge wins.
    let retreatAtZeroState =
        { raidBase with
            QrfRemainingSeconds = Some 0.5f
            Patrol = Map.empty
            Soldiers =
                raidBase.Soldiers
                |> Map.map (fun _ s -> { s with Position = Simulation.DefaultMapEdgeRetreatTarget }) }
    let retreatWinStep =
        Interop.Step retreatAtZeroState 0.5f [| PlayerCommandDto.RetreatSquad() |] (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Retreated, retreatWinStep.Snapshot.Outcome)
    Assert.Empty(retreatWinStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))

    // 3. Squad wipe on the exact tick QrfRemainingSeconds hits 0.0 -> Defeat wins.
    let defeatAtZeroState =
        { raidBase with
            QrfRemainingSeconds = Some 0.5f
            Soldiers =
                raidBase.Soldiers
                |> Map.map (fun _ s -> { s with Hp = 0 }) }
    let defeatWinStep = Interop.Step defeatAtZeroState 0.5f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(MissionOutcomeKind.Defeat, defeatWinStep.Snapshot.Outcome)
    Assert.Empty(defeatWinStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf))

    // AC-3 & AC-4: When InProgress hits QrfRemainingSeconds <= 0.0f, squad scatters in Fighting Order.
    let ammoPocket = { Kind = SupplyKind.Ammo556; Quantity = 20 }
    let medsPocket = { Kind = SupplyKind.Meds; Quantity = 1 }
    let lostPocket = { Kind = SupplyKind.Batteries; Quantity = 2 }

    let aboutToScatter =
        { raidBase with
            QrfRemainingSeconds = Some 0.75f
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 15.0f)
            CachedBergenLoot =
                [ { Kind = SupplyKind.Rations; Quantity = 4 }
                  { Kind = SupplyKind.Fuel; Quantity = 3 } ]
            Soldiers =
                raidBase.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Hp = 65
                        RevivedCap = 100
                        AmmoRounds = 45
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.DemoParts; Quantity = 1 } ]
                        ActiveOrder = Interact(NodeId "node-shed")
                        ActiveInteraction = Some(Searching(NodeId "node-shed", 1.5f, 3.0f))
                        PocketItem = Some ammoPocket }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Hp = 25
                        RevivedCap = 25
                        AmmoRounds = 30
                        CarryingBergen = false
                        CarriedBergenLoot = []
                        PocketItem = Some medsPocket }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Hp = 80
                        RevivedCap = 100
                        AmmoRounds = 50
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.Rations; Quantity = 2 } ]
                        PocketItem = None }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        AmmoRounds = 40
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.Fuel; Quantity = 1 } ]
                        PocketItem = Some lostPocket })) }

    let scatterStep = Interop.Step aboutToScatter 1.0f Array.empty (SensorSnapshotDto(Array.empty))
    let expectedScattered = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ]
    let expectedLost = [ ActorId "soldier-4" ]

    Assert.Equal(ScatteredByQrf(expectedScattered, expectedLost), scatterStep.State.Outcome)
    Assert.Equal(Some 0.0f, scatterStep.State.QrfRemainingSeconds)
    Assert.Equal(Uncached, scatterStep.State.BergenCache)
    Assert.Empty(scatterStep.State.CachedBergenLoot)

    Assert.Equal(MissionOutcomeKind.Scattered, scatterStep.Snapshot.Outcome)
    Assert.True(scatterStep.Snapshot.HasQrfTimer)
    Assert.Equal(0.0f, scatterStep.Snapshot.QrfRemainingSeconds)
    Assert.False(scatterStep.Snapshot.HasBergenCache)
    Assert.Empty(scatterStep.Snapshot.CachedBergenLoot)
    Assert.Equal<string[]>([| "soldier-1"; "soldier-2"; "soldier-3" |], scatterStep.Snapshot.ExtractedSoldierIds)
    Assert.Equal<string[]>([| "soldier-4" |], scatterStep.Snapshot.LostSoldierIds)

    let scatterEvents = scatterStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadScatteredByQrf)
    Assert.Single(scatterEvents) |> ignore
    Assert.Equal(3, scatterEvents.[0].Damage)
    Assert.Equal(1, scatterEvents.[0].RemainingHp)

    for sid in [ "soldier-1"; "soldier-2"; "soldier-3" ] do
        let sDto = scatterStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = sid)
        Assert.False(sDto.CarryingBergen)
        Assert.Empty(sDto.CarriedBergenLoot)
        Assert.False(sDto.IsSearching)
    Assert.True((scatterStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")).HasPocketItem)

    // AC-4: Operation.resolveRaid forfeits bergens, bulk loot, shared meds, and 0-HP soldier-4 (decrementing Rifles545)
    // while carrying over survivor Hp, RevivedCap, PocketItems, and unspent personal rounds.
    let unallocated556 = max 0 (ruEquippedOp.Supplies.Ammo556 - raidBase.AllocatedAmmo556)
    let opAfterScatter = Operation.resolveRaid ruEquippedOp scatterStep.State

    Assert.Equal(ruEquippedOp.Day + 1, opAfterScatter.Day)
    Assert.Equal(OperationOutcome.OperationActive, opAfterScatter.Outcome)

    let p1 = Map.find (ActorId "soldier-1") opAfterScatter.Roster
    let p2 = Map.find (ActorId "soldier-2") opAfterScatter.Roster
    let p3 = Map.find (ActorId "soldier-3") opAfterScatter.Roster
    let p4 = Map.find (ActorId "soldier-4") opAfterScatter.Roster

    Assert.False(p1.IsDead)
    Assert.Equal(65, p1.Hp)
    Assert.Equal(100, p1.RevivedCap)
    Assert.Equal(Some ammoPocket, p1.PocketItem)

    Assert.False(p2.IsDead)
    Assert.Equal(25, p2.Hp)
    Assert.Equal(25, p2.RevivedCap)
    Assert.Equal(Some medsPocket, p2.PocketItem)

    Assert.False(p3.IsDead)
    Assert.Equal(80, p3.Hp)
    Assert.Equal(None, p3.PocketItem)

    Assert.True(p4.IsDead)
    Assert.Equal(0, p4.Hp)
    Assert.Equal(None, p4.PocketItem)

    // Bulk rations, fuel, demo parts forfeited; shared bergen medkits forfeited (only soldier-2's 1x pocket Meds returns).
    Assert.Equal(ruEquippedOp.Supplies.Rations, opAfterScatter.Supplies.Rations)
    Assert.Equal(ruEquippedOp.Supplies.Fuel, opAfterScatter.Supplies.Fuel)
    Assert.Equal(ruEquippedOp.Supplies.DemolitionParts, opAfterScatter.Supplies.DemolitionParts)
    Assert.Equal(1, opAfterScatter.Supplies.Meds)
    // Lost soldier-4's Ru545 rifle is forfeited (1 -> 0); survivor unspent 5.56 rounds (45 + 30 + 50) + pocket 20 return.
    Assert.Equal(0, opAfterScatter.Supplies.Rifles545)
    Assert.Equal(unallocated556 + 45 + 30 + 50 + 20, opAfterScatter.Supplies.Ammo556)
    Assert.Equal(max 0 (ruEquippedOp.Supplies.Ammo545 - raidBase.AllocatedAmmo545), opAfterScatter.Supplies.Ammo545)

    // Next day's raid drops KIA soldier-4 and preserves survivor pocket items and RevivedCap.
    let day2Raid = Operation.beginRaid opAfterScatter
    Assert.False(Map.containsKey (ActorId "soldier-4") day2Raid.Soldiers)
    Assert.Equal(Some ammoPocket, (Map.find (ActorId "soldier-1") day2Raid.Soldiers).PocketItem)
    Assert.Equal(Some medsPocket, (Map.find (ActorId "soldier-2") day2Raid.Soldiers).PocketItem)
    Assert.Equal(25, (Map.find (ActorId "soldier-2") day2Raid.Soldiers).RevivedCap)

[<Fact>]
let ``TacticalHud_formats_Qrf_covert_countdown_and_scattered_banner_without_mouse_filter_regressions`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    let hudCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))
    let hostCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs"))

    Assert.Contains("QrfStatusLabel", hudTscnText)
    Assert.Contains("""[node name="QrfCountdownBanner" type="PanelContainer" parent="TopCenter/BannerStack"]""", hudTscnText)
    Assert.Contains("QrfCountdownHeaderLabel", hudTscnText)
    Assert.Contains("QrfCountdownTimerLabel", hudTscnText)
    Assert.Contains("QrfCountdownBar", hudTscnText)
    Assert.Contains("QRF INBOUND — EXTRACT NOW", hudTscnText)
    Assert.Contains("SquadScatteredBanner", hudTscnText)
    Assert.Contains("QRF OVERRUN — SCATTERED", hudTscnText)
    Assert.Contains("ScatterReturnToHideoutButton", hudTscnText)
    Assert.Contains("QrfTriggered", hudCsText)
    Assert.Contains("SquadScatteredByQrf", hudCsText)
    Assert.Contains("SquadScatteredByQrf", hostCsText)

    let scatterBtnMatch = Regex.Match(hudTscnText, @"\[node name=""ScatterReturnToHideoutButton""[^\]]*\]([\s\S]*?)(?=\n\[node |\z)")
    Assert.True(scatterBtnMatch.Success, "Expected ScatterReturnToHideoutButton in TacticalHud.tscn")
    let scatterBtnBlock = scatterBtnMatch.Groups.[1].Value
    Assert.Contains("visible = false", scatterBtnBlock)
    Assert.Contains("mouse_filter = 0", scatterBtnBlock)
    Assert.Contains("focus_mode = 0", scatterBtnBlock)
    Assert.Contains("text = \"RETURN TO HIDEOUT\"", scatterBtnBlock)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscnText) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) then
            if nodeType = "Button" then
                Assert.True(body.Contains("mouse_filter = 0"), $"Button {nodeName} must set mouse_filter = 0")
                Assert.True(body.Contains("focus_mode = 0"), $"Button {nodeName} must set focus_mode = 0")
            else
                Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) must retain mouse_filter = 2")

    let loadCtx, asm = loadStayBehindAssembly "StayBehindQrfScatterHudTest"
    try
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let actorPresenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)

        Assert.NotNull(hudType.GetProperty("IsSquadScatteredBannerVisible", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("SquadScatteredText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("ScatterSummaryText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("QrfStatusText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("IsQrfCountdownBannerVisible", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("QrfCountdownHeaderText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("QrfCountdownTimerText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("QrfCountdownProgressValue", BindingFlags.Public ||| BindingFlags.Instance))

        let formatQrf = hudType.GetMethod("FormatQrfStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let shouldShowBanner = hudType.GetMethod("ShouldShowQrfCountdownBanner", BindingFlags.Public ||| BindingFlags.Static)
        let formatBannerHeader = hudType.GetMethod("FormatQrfCountdownHeaderText", BindingFlags.Public ||| BindingFlags.Static)
        let formatBannerClock = hudType.GetMethod("FormatQrfCountdownClockText", BindingFlags.Public ||| BindingFlags.Static)
        let computeProgress = hudType.GetMethod("ComputeQrfCountdownProgressPercent", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatQrf)
        Assert.NotNull(shouldShowBanner)
        Assert.NotNull(formatBannerHeader)
        Assert.NotNull(formatBannerClock)
        Assert.NotNull(computeProgress)

        let opRaid = Operation.beginRaid (Operation.createNew ())
        let covertSnap = Interop.ToSnapshot opRaid
        Assert.Equal("QRF: COVERT", formatQrf.Invoke(null, [| box covertSnap |]) :?> string)
        Assert.False(shouldShowBanner.Invoke(null, [| box covertSnap |]) :?> bool)

        let countdown120Snap = Interop.ToSnapshot { opRaid with QrfRemainingSeconds = Some 120.0f }
        Assert.Equal("QRF: 02:00", formatQrf.Invoke(null, [| box countdown120Snap |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box countdown120Snap |]) :?> bool)
        Assert.Equal("QRF INBOUND — EXTRACT NOW", formatBannerHeader.Invoke(null, [| box countdown120Snap |]) :?> string)
        Assert.Equal("02:00", formatBannerClock.Invoke(null, [| box countdown120Snap |]) :?> string)

        let countdown90Snap = Interop.ToSnapshot { opRaid with QrfRemainingSeconds = Some 90.0f }
        Assert.Equal("QRF: 01:30", formatQrf.Invoke(null, [| box countdown90Snap |]) :?> string)
        Assert.Equal(75.0, computeProgress.Invoke(null, [| box 90.0f; box 120.0f |]) :?> double, 3)

        let countdown4Snap = Interop.ToSnapshot { opRaid with QrfRemainingSeconds = Some 4.2f }
        Assert.Equal("QRF: 00:05", formatQrf.Invoke(null, [| box countdown4Snap |]) :?> string)
        Assert.Equal("QRF IMMINENT — EXTRACT NOW!", formatBannerHeader.Invoke(null, [| box countdown4Snap |]) :?> string)
        Assert.Equal("00:05", formatBannerClock.Invoke(null, [| box countdown4Snap |]) :?> string)

        let countdownZeroSnap = Interop.ToSnapshot { opRaid with QrfRemainingSeconds = Some 0.0f }
        Assert.Equal("QRF: 00:00", formatQrf.Invoke(null, [| box countdownZeroSnap |]) :?> string)

        let formatScatter = hudType.GetMethod("FormatScatterSummaryText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatScatter)
        Assert.Equal("SCATTERED: 3 | LOST: 1", formatScatter.Invoke(null, [| box 3; box 1 |]) :?> string)

        let shouldShow = hudType.GetMethod("ShouldShowReturnToHideoutButton", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldShow)
        Assert.True(shouldShow.Invoke(null, [| box true; box MissionOutcomeKind.Scattered |]) :?> bool)
        Assert.False(shouldShow.Invoke(null, [| box false; box MissionOutcomeKind.Scattered |]) :?> bool)

        let coord = Activator.CreateInstance(coordType)
        let tryComplete = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let scatteredState =
            { opRaid with
                QrfRemainingSeconds = Some 0.0f
                Outcome = ScatteredByQrf([ ActorId "soldier-1"; ActorId "soldier-2" ], [ ActorId "soldier-3" ]) }
        Assert.True(tryComplete.Invoke(null, [| coord; box scatteredState; box true |]) :?> bool)

        let formatStash = actorPresenterType.GetMethod("FormatBergenStashText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.Equal("BERGENS [LOST]", formatStash.Invoke(null, [| box (Interop.ToSnapshot scatteredState) |]) :?> string)

        let formatSquadBergen = hudType.GetMethod("FormatSquadBergenStatusText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSquadBergen)
        Assert.Equal("BERGEN: FORFEITED", formatSquadBergen.Invoke(null, [| box false; box false; box MissionOutcomeKind.Scattered |]) :?> string)
        Assert.Equal("BERGEN: CARRIED", formatSquadBergen.Invoke(null, [| box false; box false; box MissionOutcomeKind.InProgress |]) :?> string)
        Assert.Equal("BERGEN: CACHED", formatSquadBergen.Invoke(null, [| box true; box false; box MissionOutcomeKind.InProgress |]) :?> string)

        let formatSelectedBergen = hudType.GetMethod("FormatSelectedBergenStatusText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSelectedBergen)
        Assert.Equal("BERGEN: FORFEITED", formatSelectedBergen.Invoke(null, [| box false; box MissionOutcomeKind.Scattered |]) :?> string)
        Assert.Equal("BERGEN: CARRIED", formatSelectedBergen.Invoke(null, [| box false; box MissionOutcomeKind.InProgress |]) :?> string)
        Assert.Equal("BERGEN: CACHED", formatSelectedBergen.Invoke(null, [| box true; box MissionOutcomeKind.InProgress |]) :?> string)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Legacy_Slice1_scenarios_keep_EnableQrfTimer_false`` () =
    let patrolAiState = Interop.CreatePatrolAiScenario(Interop.DefaultPatrolAiConfig())
    let combatState = Interop.CreateCombatScenario(Interop.DefaultCombatConfig())
    let survivalState = Interop.CreateSurvivalScenario(Interop.DefaultSurvivalConfig())
    let slice1Cfg = Interop.DefaultSlice1Config()
    let slice1State = Interop.CreateSlice1Scenario slice1Cfg

    Assert.False(patrolAiState.EnableQrfTimer)
    Assert.False(combatState.EnableQrfTimer)
    Assert.False(survivalState.EnableQrfTimer)
    Assert.False(slice1Cfg.EnableQrfTimer)
    Assert.False(slice1State.EnableQrfTimer)
    Assert.Equal(None, slice1State.QrfRemainingSeconds)

    let slice1Snap = Interop.ToSnapshot slice1State
    Assert.False(slice1Snap.IsQrfEnabled)
    Assert.False(slice1Snap.HasQrfTimer)

    // Stepping gunfire and confirmed patrol engagement past 120s must never start QRF or scatter in Slice 1.
    let cfg : Slice1ScenarioConfigDto =
        { slice1Cfg with
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = [| Vec3.create 0.0f 0.0f -8.0f |] } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    let mutable state =
        { seeded with
            Soldiers = seeded.Soldiers |> Map.map (fun _ s -> { s with Hp = 1000 })
            Patrol = seeded.Patrol |> Map.map (fun _ m -> { m with Hp = 1000; Awareness = 1.0f; Posture = Engaging }) }

    let sight = buildFullSightlines (Interop.ToSnapshot state)
    let shotStep = Interop.Step state 0.5f [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |] (SensorSnapshotDto(Array.empty, sight))
    state <- shotStep.State
    Assert.Contains(shotStep.Events, fun e -> e.Kind = SimEventKind.ShotFired)
    Assert.Equal(None, state.QrfRemainingSeconds)
    Assert.Empty(shotStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered || e.Kind = SimEventKind.SquadScatteredByQrf))

    for _ in 1 .. 150 do
        let step = Interop.Step state 1.0f Array.empty (SensorSnapshotDto(Array.empty))
        state <- step.State
        Assert.Equal(None, state.QrfRemainingSeconds)
        Assert.Equal(MissionOutcomeKind.InProgress, step.Snapshot.Outcome)
        Assert.Empty(step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.QrfTriggered || e.Kind = SimEventKind.SquadScatteredByQrf))
