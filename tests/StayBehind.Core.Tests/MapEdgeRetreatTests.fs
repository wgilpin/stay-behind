module StayBehind.Core.Tests.MapEdgeRetreatTests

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

[<Fact>]
let ``OrderRetreatSquad_and_OrderRetreatMapEdge_drop_bergens_and_resolve_RetreatedMapEdge_at_south_lane_exit`` () =
    // Slice 1 (AllowOpenExtraction = false) must reject retreat commands.
    let slice1Cfg = Interop.DefaultSlice1Config()
    let slice1 = Interop.CreateSlice1Scenario slice1Cfg
    let slice1Rejected =
        Interop.Step
            slice1
            0.25f
            [| PlayerCommandDto.RetreatMapEdge("soldier-1")
               PlayerCommandDto.RetreatSquad() |]
            (SensorSnapshotDto(Array.empty))

    Assert.Equal(MissionOutcomeKind.InProgress, slice1Rejected.Snapshot.Outcome)
    for s in slice1Rejected.Snapshot.Soldiers do
        Assert.Equal(OrderKind.Hold, s.OrderKind)

    // Campaign raid (AllowOpenExtraction = true), uncached bergens, patrol unrouted.
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            AllowOpenExtraction = true
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = true
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 21.0f }
                   { Id = "soldier-2"; Position = Vec3.create 1.5f 0.0f 17.5f }
                   { Id = "soldier-3"; Position = Vec3.create -1.5f 0.0f 12.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    let shedLoot =
        [ { Kind = SupplyKind.Rations; Quantity = 2 } ]
    let activeInteraction =
        Some(Searching(NodeId "node-shed", 2.0f, 3.0f))

    let preparedState =
        { seeded with
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Stance = SoldierStance.Kneeling
                        CarryingBergen = true
                        CarriedBergenLoot = shedLoot
                        ActiveOrder = Interact(NodeId "node-shed")
                        ActiveInteraction = activeInteraction }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Stance = SoldierStance.Prone
                        Stamina = 0.0f
                        CarryingBergen = true
                        CarriedBergenLoot = shedLoot }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        CarryingBergen = false })) }

    // Single-soldier OrderRetreatMapEdge drops bergen, cancels interaction, sets Standing + IsSprinting + RetreatMapEdge.
    let singlePreview =
        Interop.PreviewCommands preparedState [| PlayerCommandDto.RetreatMapEdge("soldier-1") |]

    let s1Single = singlePreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Single = singlePreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.RetreatMapEdge, s1Single.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Single.Stance)
    Assert.True(s1Single.IsSprinting)
    Assert.False(s1Single.CarryingBergen)
    Assert.Empty(s1Single.CarriedBergenLoot)
    Assert.False(s1Single.IsSearching)
    Assert.Equal(OrderKind.Hold, s2Single.OrderKind)
    Assert.True(s2Single.CarryingBergen)

    // Squad OrderRetreatSquad transitions all living soldiers, clamps sprint by stamina, and leaves downed soldier Hold.
    let squadPreview =
        Interop.PreviewCommands preparedState [| PlayerCommandDto.RetreatSquad() |]

    let s1Squad = squadPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Squad = squadPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Squad = squadPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    Assert.Equal(OrderKind.RetreatMapEdge, s1Squad.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Squad.Stance)
    Assert.True(s1Squad.IsSprinting)
    Assert.False(s1Squad.CarryingBergen)
    Assert.Empty(s1Squad.CarriedBergenLoot)
    Assert.False(s1Squad.IsSearching)

    Assert.Equal(OrderKind.RetreatMapEdge, s2Squad.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2Squad.Stance)
    Assert.False(s2Squad.IsSprinting)
    Assert.False(s2Squad.CarryingBergen)
    Assert.Empty(s2Squad.CarriedBergenLoot)

    Assert.Equal(OrderKind.Hold, s3Squad.OrderKind)
    Assert.False(s3Squad.IsSprinting)

    // Stepping toward southern sunken-lane exit (0, 0, 25.5) resolves RetreatedMapEdge once all living soldiers enter zone (Z >= 24.5 and within 4.5m).
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.normalize (Vec3.sub Simulation.DefaultMapEdgeRetreatTarget (Vec3.create 1.5f 0.0f 17.5f)) } |])

    // Tick 1 (dt = 1.0s): soldier-1 reaches target (25.5), soldier-2 only advances ~4m from Z=17.5 to Z~21.4 -> still InProgress.
    let tick1 = Interop.Step preparedState 1.0f [| PlayerCommandDto.RetreatSquad() |] sensors
    Assert.Equal(MissionOutcomeKind.InProgress, tick1.Snapshot.Outcome)
    Assert.False(tick1.Snapshot.IsPatrolRouted)
    Assert.False(tick1.Snapshot.HasBergenCache)
    Assert.Empty(tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadRetreatedMapEdge))

    // Tick 2 (dt = 1.5s): soldier-2 reaches southern exit zone -> RetreatedMapEdge.
    let sensorsTick2 =
        let s2Pos = (tick1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")).Position
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.normalize (Vec3.sub Simulation.DefaultMapEdgeRetreatTarget s2Pos) } |])

    let tick2 = Interop.Step tick1.State 1.5f Array.empty sensorsTick2
    let expectedRetreated = [ ActorId "soldier-1"; ActorId "soldier-2" ]
    let expectedLost = [ ActorId "soldier-3" ]

    Assert.Equal(RetreatedMapEdge(expectedRetreated, expectedLost), tick2.State.Outcome)
    Assert.Equal(MissionOutcomeKind.Retreated, tick2.Snapshot.Outcome)
    Assert.Equal<string[]>([| "soldier-1"; "soldier-2" |], tick2.Snapshot.ExtractedSoldierIds)
    Assert.Equal<string[]>([| "soldier-3" |], tick2.Snapshot.LostSoldierIds)

    let retreatEvents =
        tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadRetreatedMapEdge)
    Assert.Single(retreatEvents) |> ignore

    // Verify SpatialSensorService routes OrderKind.RetreatMapEdge toward DefaultMapEdgeRetreatTarget.
    let loadCtx, asm = loadStayBehindAssembly "StayBehindMapEdgeRetreatTest1"
    try
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let tryResolve = sensorType.GetMethod("TryResolveSoldierNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(tryResolve)

        let args : obj[] = [| box squadPreview; box s1Squad; box Vec3.zero |]
        let ok = tryResolve.Invoke(null, args) :?> bool
        let resolvedTarget = args.[2] :?> Vec3
        Assert.True(ok)
        Assert.Equal(Vec3.create 0.0f 0.0f 25.5f, resolvedTarget)
    finally
        loadCtx.Unload()

[<Fact>]
let ``RetreatedMapEdge_preserves_survivor_PocketItem_while_forfeiting_CachedBergenLoot_CarriedBergenLoot_and_downed_casualties`` () =
    let op0 = Operation.createNewWithSeed 42u
    let raid0 = Operation.beginRaid op0

    let ammoPocket = { Kind = SupplyKind.Ammo556; Quantity = 20 }
    let medsPocket = { Kind = SupplyKind.Meds; Quantity = 1 }
    let lostPocket = { Kind = SupplyKind.Batteries; Quantity = 2 }

    let retreatedRaid =
        { raid0 with
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 12.0f)
            CachedBergenLoot =
                [ { Kind = SupplyKind.Rations; Quantity = 3 }
                  { Kind = SupplyKind.Fuel; Quantity = 2 } ]
            Soldiers =
                raid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Hp = 65
                        RevivedCap = 100
                        CarryingBergen = false
                        CarriedBergenLoot = []
                        PocketItem = Some ammoPocket }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Hp = 25
                        RevivedCap = 25
                        CarryingBergen = false
                        CarriedBergenLoot = []
                        PocketItem = Some medsPocket }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Hp = 80
                        RevivedCap = 100
                        CarryingBergen = false
                        CarriedBergenLoot = [ { Kind = SupplyKind.Fuel; Quantity = 1 } ]
                        PocketItem = None }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.Rations; Quantity = 2 } ]
                        PocketItem = Some lostPocket }))
            Outcome =
                RetreatedMapEdge(
                    [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ],
                    [ ActorId "soldier-4" ]) }

    let op1 = Operation.resolveRaid op0 retreatedRaid
    Assert.Equal(op0.Day + 1, op1.Day)
    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)

    let p1 = Map.find (ActorId "soldier-1") op1.Roster
    let p2 = Map.find (ActorId "soldier-2") op1.Roster
    let p3 = Map.find (ActorId "soldier-3") op1.Roster
    let p4 = Map.find (ActorId "soldier-4") op1.Roster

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

    // Subsequent raid drops dead soldier-4, starts with empty CachedBergenLoot & CarriedBergenLoot, and preserves survivor PocketItems.
    let raidDay2 = Operation.beginRaid op1
    Assert.False(Map.containsKey (ActorId "soldier-4") raidDay2.Soldiers)
    Assert.Empty(raidDay2.CachedBergenLoot)
    for _, s in Map.toList raidDay2.Soldiers do
        Assert.Empty(s.CarriedBergenLoot)

    Assert.Equal(Some ammoPocket, (Map.find (ActorId "soldier-1") raidDay2.Soldiers).PocketItem)
    Assert.Equal(Some medsPocket, (Map.find (ActorId "soldier-2") raidDay2.Soldiers).PocketItem)
    Assert.Equal(25, (Map.find (ActorId "soldier-2") raidDay2.Soldiers).RevivedCap)
    Assert.Equal(None, (Map.find (ActorId "soldier-3") raidDay2.Soldiers).PocketItem)

[<Fact>]
let ``CommandController_R_hotkey_and_TacticalHud_retreat_banner_route_back_to_HideoutScreen`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let cmdText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let hudCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    let hostText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs"))

    Assert.Contains("Key.R", cmdText)
    Assert.Contains("HandleRetreatSquad", cmdText)
    Assert.Contains("PlayerCommandDto.RetreatSquad()", cmdText)
    Assert.Contains("SquadRetreatedMapEdge", hostText)

    Assert.Contains("SquadRetreatedBanner", hudTscnText)
    Assert.Contains("SQUAD RETREATED — BERGENS LOST", hudTscnText)
    Assert.Contains("RetreatReturnToHideoutButton", hudTscnText)
    Assert.Contains("R Retreat", hudTscnText)
    Assert.Contains("SquadRetreatedMapEdge", hudCsText)

    // Verify RetreatReturnToHideoutButton attributes and mouse_filter = 2 on all non-button controls.
    let retreatBtnMatch = Regex.Match(hudTscnText, @"\[node name=""RetreatReturnToHideoutButton""[^\]]*\]([\s\S]*?)(?=\n\[node |\z)")
    Assert.True(retreatBtnMatch.Success, "Expected RetreatReturnToHideoutButton in TacticalHud.tscn")
    let retreatBtnBlock = retreatBtnMatch.Groups.[1].Value
    Assert.Contains("visible = false", retreatBtnBlock)
    Assert.Contains("mouse_filter = 0", retreatBtnBlock)
    Assert.Contains("focus_mode = 0", retreatBtnBlock)
    Assert.Contains("text = \"RETURN TO HIDEOUT\"", retreatBtnBlock)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscnText) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) && nodeType <> "Button" then
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) must retain mouse_filter = 2")

    let loadCtx, asm = loadStayBehindAssembly "StayBehindMapEdgeRetreatTest3"
    try
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let actorPresenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)

        Assert.NotNull(cmdType.GetMethod("HandleRetreatSquad", BindingFlags.Public ||| BindingFlags.Instance))
        let canTriggerMethod = cmdType.GetMethod("CanTriggerRetreatSquad", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(canTriggerMethod)
        Assert.True(canTriggerMethod.Invoke(null, [| box true; box (int MissionOutcomeKind.InProgress) |]) :?> bool)
        Assert.False(canTriggerMethod.Invoke(null, [| box false; box (int MissionOutcomeKind.InProgress) |]) :?> bool)
        Assert.False(canTriggerMethod.Invoke(null, [| box true; box (int MissionOutcomeKind.Retreated) |]) :?> bool)

        Assert.NotNull(coordType.GetProperty("IsOperationActive", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(sessionType.GetProperty("IsOperationActive", BindingFlags.Public ||| BindingFlags.Instance))

        let opCtor = coordType.GetConstructor(Array.empty)
        let coord = opCtor.Invoke(Array.empty)
        Assert.True(coordType.GetProperty("IsOperationActive").GetValue(coord) :?> bool)

        Assert.NotNull(hudType.GetProperty("IsSquadRetreatedBannerVisible", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("SquadRetreatedText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("RetreatSummaryText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("IsReturnToHideoutVisible", BindingFlags.Public ||| BindingFlags.Instance))

        let shouldShow2 =
            hudType.GetMethod("ShouldShowReturnToHideoutButton", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldShow2)
        Assert.True(shouldShow2.Invoke(null, [| box true; box MissionOutcomeKind.Retreated |]) :?> bool)
        Assert.False(shouldShow2.Invoke(null, [| box false; box MissionOutcomeKind.Retreated |]) :?> bool)

        let shouldShow3 =
            hudType.GetMethod("ShouldShowReturnToHideoutButtonForOperation", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldShow3)
        Assert.True(shouldShow3.Invoke(null, [| box true; box true; box MissionOutcomeKind.Retreated |]) :?> bool)
        Assert.False(shouldShow3.Invoke(null, [| box true; box false; box MissionOutcomeKind.Retreated |]) :?> bool)

        let formatSummary = hudType.GetMethod("FormatRetreatSummaryText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSummary)
        Assert.Equal("RETREATED: 3 | LOST: 1", formatSummary.Invoke(null, [| box 3; box 1 |]) :?> string)

        // Verify TryCompleteCampaignRaid resolves coordinator cleanly on RetreatedMapEdge.
        let tryComplete = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let raid0 = Operation.beginRaid (Operation.createNew ())
        let retreatedState =
            { raid0 with
                Outcome = RetreatedMapEdge([ ActorId "soldier-1"; ActorId "soldier-2" ], [ ActorId "soldier-3" ]) }
        Assert.True(tryComplete.Invoke(null, [| coord; box retreatedState; box true |]) :?> bool)

        // Verify ActorPresenter.FormatBergenStashText reflects lost bergens on Retreated.
        let formatStash = actorPresenterType.GetMethod("FormatBergenStashText", BindingFlags.Public ||| BindingFlags.Static)
        let retreatedSnap = Interop.ToSnapshot retreatedState
        Assert.Equal("BERGENS [LOST]", formatStash.Invoke(null, [| box retreatedSnap |]) :?> string)
    finally
        loadCtx.Unload()
