module StayBehind.Core.Tests.TacticalKitBarTests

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

let private withStayBehindAssembly (contextName: string) (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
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

[<Fact>]
let ``TacticalHud_kit_bar_renders_carried_kit_enforces_mouse_filter_and_dispatches_UseKitItem`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let hudTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn")
    let hudTscn = File.ReadAllText(hudTscnPath)

    // AC-2: SelectedKitBar + buttons exist in TacticalHud.tscn with strict mouse_filter / focus_mode and zero BoxMesh
    Assert.DoesNotContain("BoxMesh", hudTscn)
    Assert.Contains("""[node name="SelectedKitBar" type="VBoxContainer" parent="BottomLeft/SelectedSoldierCard/MarginContainer/CardStack"]""", hudTscn)
    Assert.Contains("""[node name="KitWeaponsRow" type="HBoxContainer" parent="BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar"]""", hudTscn)
    Assert.Contains("""[node name="KitGearRow" type="HBoxContainer" parent="BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar"]""", hudTscn)
    Assert.Contains("""[node name="KitOrdnanceRow" type="HBoxContainer" parent="BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar"]""", hudTscn)

    for btnName in [ "KitPrimaryButton"; "KitSidearmButton"; "KitDaggerButton"; "KitFragButton" ] do
        let btnRx = Regex($"""\[node name="{btnName}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = btnRx.Match(hudTscn)
        Assert.True(m.Success, $"Expected Button node {btnName} in TacticalHud.tscn")
        Assert.Contains("mouse_filter = 0", m.Value)
        Assert.Contains("focus_mode = 0", m.Value)

    for labelName in [ "KitEntryToolLabel"; "KitOrdnanceLabel" ] do
        let lblRx = Regex($"""\[node name="{labelName}" type="Label"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = lblRx.Match(hudTscn)
        Assert.True(m.Success, $"Expected Label node {labelName} in TacticalHud.tscn")
        Assert.Contains("mouse_filter = 2", m.Value)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscn) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) then
            if nodeType = "Button" then
                Assert.True(body.Contains("mouse_filter = 0"), $"Button {nodeName} must set mouse_filter = 0")
                Assert.True(body.Contains("focus_mode = 0"), $"Button {nodeName} must set focus_mode = 0")
            else
                Assert.True(body.Contains("mouse_filter = 2"), $"Control {nodeName} ({nodeType}) must set mouse_filter = 2")

    // Hydrated Day-1 raid snapshot (soldier-1: SUPP 5.56 + BoltCutters + Frag + Smoke, no 9mm/dagger;
    // soldier-2: .22 LR + 9mm + F-S dagger + Frag + Smoke; soldier-3: SUPP 5.56 + PryBar + Frag + PE8 + Thermite;
    // soldier-4: M4 5.56 + Frag + Claymore)
    let op = Operation.createNew ()
    let raid = Operation.beginRaid op
    let snap = Interop.ToSnapshot raid
    let s1 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4 = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    withStayBehindAssembly "StayBehindTacticalKitBarTest" (fun _ asm ->
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        // AC-1: BuildSelectedKitBarState reflects loadout, active slot, disabled unowned weapons, entry tool, and ordnance
        let buildKitState = hudType.GetMethod("BuildSelectedKitBarState", publicStatic)
        Assert.NotNull(buildKitState)

        let getProp (obj: obj) (propName: string) =
            obj.GetType().GetProperty(propName, publicInstance).GetValue(obj)

        let s1State = buildKitState.Invoke(null, [| box s1; box false |])
        Assert.True(getProp s1State "IsVisible" :?> bool)
        Assert.Contains("SUPP 5.56", getProp s1State "PrimaryButtonText" :?> string)
        Assert.True(getProp s1State "PrimaryButtonEnabled" :?> bool)
        Assert.True(getProp s1State "PrimaryButtonPressed" :?> bool)
        Assert.False(getProp s1State "SidearmButtonEnabled" :?> bool)
        Assert.False(getProp s1State "SidearmButtonPressed" :?> bool)
        Assert.False(getProp s1State "DaggerButtonEnabled" :?> bool)
        Assert.False(getProp s1State "DaggerButtonPressed" :?> bool)
        Assert.Contains("CUTTERS", getProp s1State "EntryToolText" :?> string)
        Assert.Contains("FRAG x1", getProp s1State "FragButtonText" :?> string)
        Assert.True(getProp s1State "FragButtonEnabled" :?> bool)
        Assert.False(getProp s1State "FragButtonPressed" :?> bool)
        Assert.Contains("SMOKE x1", getProp s1State "OrdnanceSummaryText" :?> string)

        // soldier-2 switched to Sidearm9mm + grenade targeting disabled
        let s2SwitchedSnap =
            (Interop.Step raid 0.1f [| PlayerCommandDto.UseKitItem("soldier-2", "weapon:Sidearm9mm") |] (SensorSnapshotDto(Array.empty, Array.empty))).Snapshot
        let s2Switched = s2SwitchedSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
        let s2State = buildKitState.Invoke(null, [| box s2Switched; box true |])
        Assert.Contains(".22 LR", getProp s2State "PrimaryButtonText" :?> string)
        Assert.Contains("25", getProp s2State "PrimaryButtonText" :?> string)
        Assert.False(getProp s2State "PrimaryButtonPressed" :?> bool)
        Assert.True(getProp s2State "SidearmButtonEnabled" :?> bool)
        Assert.True(getProp s2State "SidearmButtonPressed" :?> bool)
        Assert.Contains("9MM", getProp s2State "SidearmButtonText" :?> string)
        Assert.Contains("20", getProp s2State "SidearmButtonText" :?> string)
        Assert.True(getProp s2State "DaggerButtonEnabled" :?> bool)
        Assert.False(getProp s2State "DaggerButtonPressed" :?> bool)
        Assert.True(getProp s2State "FragButtonPressed" :?> bool)

        // soldier-3 shows PryBar + PE8 + Thermite; soldier-4 shows Claymore
        let s3State = buildKitState.Invoke(null, [| box s3; box false |])
        Assert.Contains("PRY BAR", getProp s3State "EntryToolText" :?> string)
        let s3Ord = getProp s3State "OrdnanceSummaryText" :?> string
        Assert.Contains("PE8 x1", s3Ord)
        Assert.Contains("THERM x1", s3Ord)

        let s4State = buildKitState.Invoke(null, [| box s4; box false |])
        Assert.Contains("M4 5.56", getProp s4State "PrimaryButtonText" :?> string)
        Assert.Contains("CLAY x1", getProp s4State "OrdnanceSummaryText" :?> string)
        Assert.Contains("NONE", getProp s4State "EntryToolText" :?> string)

        // Dead soldier hides kit bar and disables all buttons
        let deadS2 = { s2 with Hp = 0 }
        let deadState = buildKitState.Invoke(null, [| box deadS2; box false |])
        Assert.False(getProp deadState "IsVisible" :?> bool)
        Assert.False(getProp deadState "PrimaryButtonEnabled" :?> bool)
        Assert.False(getProp deadState "FragButtonEnabled" :?> bool)

        // TacticalHud exposes instance properties for kit strip inspection
        for propName in
            [ "IsSelectedKitBarVisible"
              "SelectedKitPrimaryText"
              "SelectedKitSidearmText"
              "SelectedKitDaggerText"
              "SelectedKitEntryToolText"
              "SelectedKitFragText"
              "SelectedKitOrdnanceText"
              "IsSelectedKitPrimaryActive"
              "IsSelectedKitSidearmActive"
              "IsSelectedKitDaggerActive"
              "IsSelectedKitSidearmEnabled"
              "IsSelectedKitDaggerEnabled"
              "IsSelectedKitFragEnabled" ] do
            Assert.NotNull(hudType.GetProperty(propName, publicInstance))

        // AC-3: CommandController.KitActions resolves UseKitItem for carried weapons & rejects unowned/dead slots
        let tryResolveKitWeapon = cmdType.GetMethod("TryResolveUseKitWeaponCommand", publicStatic)
        Assert.NotNull(tryResolveKitWeapon)
        Assert.NotNull(cmdType.GetMethod("HandleUseKitWeapon", publicInstance))
        Assert.NotNull(cmdType.GetMethod("HandleSelectKitWeaponSlot", publicInstance))
        Assert.NotNull(cmdType.GetMethod("HandleUseKitFragGrenade", publicInstance))

        let okSidearmArgs : obj[] = [| box snap; box "soldier-2"; box "Sidearm9mm"; null |]
        Assert.True(tryResolveKitWeapon.Invoke(null, okSidearmArgs) :?> bool)
        let cmdSidearm = okSidearmArgs.[3] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.UseKitItem, cmdSidearm.Kind)
        Assert.Equal("soldier-2", cmdSidearm.ActorId)
        Assert.Equal("weapon:Sidearm9mm", cmdSidearm.TargetId)

        let okDaggerArgs : obj[] = [| box snap; box "soldier-2"; box "DaggerFs"; null |]
        Assert.True(tryResolveKitWeapon.Invoke(null, okDaggerArgs) :?> bool)
        let cmdDagger = okDaggerArgs.[3] :?> PlayerCommandDto
        Assert.Equal("weapon:DaggerFs", cmdDagger.TargetId)

        let okPrimaryArgs : obj[] = [| box snap; box "soldier-1"; box "Primary"; null |]
        Assert.True(tryResolveKitWeapon.Invoke(null, okPrimaryArgs) :?> bool)
        let cmdPrimary = okPrimaryArgs.[3] :?> PlayerCommandDto
        Assert.Equal("weapon:Primary", cmdPrimary.TargetId)

        // soldier-1 does not carry 9mm or F-S dagger -> rejected
        let unownedSidearmArgs : obj[] = [| box snap; box "soldier-1"; box "Sidearm9mm"; null |]
        Assert.False(tryResolveKitWeapon.Invoke(null, unownedSidearmArgs) :?> bool)

        let unownedDaggerArgs : obj[] = [| box snap; box "soldier-1"; box "DaggerFs"; null |]
        Assert.False(tryResolveKitWeapon.Invoke(null, unownedDaggerArgs) :?> bool)

        // dead soldier -> rejected
        let deadRaid =
            { raid with
                Soldiers = raid.Soldiers |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
        let deadSnap = Interop.ToSnapshot deadRaid
        let deadArgs : obj[] = [| box deadSnap; box "soldier-2"; box "Sidearm9mm"; null |]
        Assert.False(tryResolveKitWeapon.Invoke(null, deadArgs) :?> bool))

[<Fact>]
let ``CommandController_G_key_grounds_HoverLocked_drone_before_grenade_targeting_ISS2`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let cmdCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let kitActionsCs = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.KitActions.cs"))
    let issuesMd = File.ReadAllText(Path.Combine(repoRoot, "docs", "sdlc", "issues.md"))

    // 1. CommandController.cs delegates G to HandleGKeyPressed() and CommandController.KitActions.cs runs HandleGroundDrone() before HandleToggleGrenadeTargeting()
    Assert.Contains("HandleGKeyPressed()", cmdCs)
    Assert.DoesNotContain("_isDroneControlMode && HandleGroundDrone()", cmdCs)
    let groundIdx = kitActionsCs.IndexOf("HandleGroundDrone()", StringComparison.Ordinal)
    let retrieveIdx = kitActionsCs.IndexOf("HandleRetrieveBergens()", StringComparison.Ordinal)
    let grenadeIdx = kitActionsCs.IndexOf("HandleToggleGrenadeTargeting()", StringComparison.Ordinal)
    Assert.True(groundIdx >= 0 && retrieveIdx > groundIdx && grenadeIdx > retrieveIdx, "Expected HandleGroundDrone -> HandleRetrieveBergens -> HandleToggleGrenadeTargeting priority in CommandController.KitActions.cs")

    // 2. docs/sdlc/issues.md marks ISS-2 fixed in epic-03-tactical-kit-bar-and-iss2-fix
    let iss2Rx = Regex("""## ISS-2[\s\S]*?(?=\n## |\z)""")
    let iss2Match = iss2Rx.Match(issuesMd)
    Assert.True(iss2Match.Success, "Expected ISS-2 section in docs/sdlc/issues.md")
    Assert.Contains("**Status:** fixed", iss2Match.Value)
    Assert.Contains("**Lands in:** epic-03-tactical-kit-bar-and-iss2-fix", iss2Match.Value)

    // 3. Reflection test on ResolveGKeyAction across HoverLocked, Piloted, Grounded, Bergen cache, and GrenadeTargeting states
    let baseRaid = Operation.beginRaid (Operation.createNew ())
    let sensors = SensorSnapshotDto(Array.empty, Array.empty)
    let opPos = baseRaid.Soldiers.[ActorId "soldier-1"].Position

    // HoverLocked drone (soldier-1 has DroneOperatorId + Grenades = 1, not in drone control mode)
    let hoverLockedRaid =
        { baseRaid with
            Drone =
                baseRaid.Drone
                |> Option.map (fun d ->
                    { d with
                        FlightMode = DroneFlightMode.HoverLocked
                        Battery = 0.8f
                        Position = Vec3.create 2.0f 12.0f -4.0f }) }
    let hoverLockedSnap = Interop.ToSnapshot hoverLockedRaid

    let pilotedRaid =
        { baseRaid with
            Drone =
                baseRaid.Drone
                |> Option.map (fun d ->
                    { d with
                        FlightMode = DroneFlightMode.Piloted
                        Battery = 0.8f }) }
    let pilotedSnap = Interop.ToSnapshot pilotedRaid

    let groundedSnap = Interop.ToSnapshot baseRaid

    let cachedNearbyRaid =
        { baseRaid with
            BergenCache = CachedAt opPos }
    let cachedNearbySnap = Interop.ToSnapshot cachedNearbyRaid

    let hoverWithNearbyCacheSnap =
        Interop.ToSnapshot { hoverLockedRaid with BergenCache = CachedAt opPos }

    withStayBehindAssembly "StayBehindIss2GKeyTest" (fun _ asm ->
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let actionEnumType = cmdType.GetNestedType("GKeyActionKind", BindingFlags.Public)
        Assert.NotNull(actionEnumType)
        Assert.NotNull(cmdType.GetMethod("HandleGKeyPressed", BindingFlags.Public ||| BindingFlags.Instance))

        let resolveGKey = cmdType.GetMethod("ResolveGKeyAction", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveGKey)

        let groundEnum = Enum.Parse(actionEnumType, "GroundDrone")
        let retrieveEnum = Enum.Parse(actionEnumType, "RetrieveBergens")
        let grenadeEnum = Enum.Parse(actionEnumType, "ToggleGrenadeTargeting")
        let noneEnum = Enum.Parse(actionEnumType, "None")

        // HoverLocked drone + _isDroneControlMode == false + soldier-1 holding Grenades > 0 -> GroundDrone (ISS-2)
        Assert.Equal(groundEnum, resolveGKey.Invoke(null, [| box hoverLockedSnap; box "soldier-1"; box false; box false |]))
        // Even with nearby bergen cache, airborne HoverLocked drone grounds first
        Assert.Equal(groundEnum, resolveGKey.Invoke(null, [| box hoverWithNearbyCacheSnap; box "soldier-1"; box false; box false |]))
        // Piloted drone -> GroundDrone
        Assert.Equal(groundEnum, resolveGKey.Invoke(null, [| box pilotedSnap; box "soldier-1"; box true; box false |]))
        // Grounded drone + nearby bergen cache -> RetrieveBergens preserved
        Assert.Equal(retrieveEnum, resolveGKey.Invoke(null, [| box cachedNearbySnap; box "soldier-1"; box false; box false |]))
        // Grounded drone + no cache nearby + soldier-1 holding Grenades > 0 -> ToggleGrenadeTargeting
        Assert.Equal(grenadeEnum, resolveGKey.Invoke(null, [| box groundedSnap; box "soldier-1"; box false; box false |]))
        // Grounded drone + already targeting -> ToggleGrenadeTargeting (cancel)
        Assert.Equal(grenadeEnum, resolveGKey.Invoke(null, [| box groundedSnap; box "soldier-1"; box false; box true |]))
        // Grounded drone + soldier with 0 grenades -> None
        let noGrenadeStep = Interop.Step baseRaid 0.1f [| PlayerCommandDto.ThrowGrenade("soldier-1", Vec3.create opPos.X 0.0f (opPos.Z - 5.0f)) |] sensors
        Assert.Equal(noneEnum, resolveGKey.Invoke(null, [| box noGrenadeStep.Snapshot; box "soldier-1"; box false; box false |])))
