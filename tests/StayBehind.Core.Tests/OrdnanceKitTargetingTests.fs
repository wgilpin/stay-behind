module StayBehind.Core.Tests.OrdnanceKitTargetingTests

open System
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

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private scenario (clay: int) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Soldiers =
                [| ({ Id = "soldier-1"; Position = v 0.0f 0.0f } : SoldierSpawnDto)
                   ({ Id = "soldier-2"; Position = v 5.0f 0.0f } : SoldierSpawnDto) |]
            Patrol = Array.empty }
    let st = Interop.CreateSlice1Scenario cfg
    { st with
        Soldiers = st.Soldiers |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with ClaymoreMines = clay } }) }

let private mineOf (owner: string) (mode: ClaymoreTriggerMode) (arming: float32) : EmplacedClaymore =
    { Id = 1
      OwnerId = ActorId owner
      Position = v 1.0f 0.0f
      Facing = v 1.0f 0.0f
      Mode = mode
      ArmingRemainingSeconds = arming }

let private snapOf (st: SimulationState) = (Interop.Step st 0.0f Array.empty emptySensors).Snapshot

let private findNode (tscn: string) (name: string) =
    let m = Text.RegularExpressions.Regex("[[]node name=\"" + name + "\" type=\"Button\"[^\\]]*[\\]]([\\s\\S]*?)(?=\\n[[]node |\\z)").Match(tscn)
    Assert.True(m.Success, "Expected " + name + " in TacticalHud.tscn")
    m.Value

[<Fact>]
let ``Kit_bar_shows_claymore_and_clacker_buttons_and_dispatches_commands`` () =
    let none = snapOf (scenario 0)
    let one = snapOf (scenario 1)
    let armedOwn = snapOf { scenario 0 with EmplacedClaymores = [ mineOf "soldier-1" ClaymoreTriggerMode.Command 0.0f ] }
    let unarmed = snapOf { scenario 0 with EmplacedClaymores = [ mineOf "soldier-1" ClaymoreTriggerMode.Command 1.0f ] }
    let otherOwner = snapOf { scenario 0 with EmplacedClaymores = [ mineOf "soldier-2" ClaymoreTriggerMode.Command 0.0f ] }
    let tripArmed = snapOf { scenario 0 with EmplacedClaymores = [ mineOf "soldier-1" ClaymoreTriggerMode.Tripwire 0.0f ] }
    let s1 (snap: SimulationSnapshotDto) = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    withStayBehindAssembly (fun repoRoot asm ->
        let tscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn"))
        for n in [ "KitClaymoreTripButton"; "KitClaymoreCommandButton"; "KitClackerButton" ] do
            Assert.Contains("mouse_filter = 0", findNode tscn n)
        Assert.DoesNotContain("BoxMesh", tscn)

        let hud = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let mineVisible = hud.GetMethod("ShouldShowKitClaymoreButtons", BindingFlags.Public ||| BindingFlags.Static)
        let clackerVisible = hud.GetMethod("ShouldShowKitClackerButton", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(mineVisible)
        Assert.NotNull(clackerVisible)
        let showMines (snap: SimulationSnapshotDto) = mineVisible.Invoke(null, [| box (s1 snap) |]) :?> bool
        let showClacker (snap: SimulationSnapshotDto) = clackerVisible.Invoke(null, [| box snap; box (s1 snap) |]) :?> bool
        Assert.True(showMines one)
        Assert.False(showClacker one)
        Assert.False(showMines none)
        Assert.True(showClacker armedOwn)
        Assert.False(showClacker unarmed)
        Assert.False(showClacker otherOwner)
        Assert.False(showClacker tripArmed)
        Assert.Equal("CLAY TRIP", hud.GetMethod("FormatKitClaymoreTripButtonText").Invoke(null, [| box (s1 one) |]) :?> string)
        Assert.Equal("CLAY CMD", hud.GetMethod("FormatKitClaymoreCommandButtonText").Invoke(null, [| box (s1 one) |]) :?> string)

        let cmd = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let tryClacker = cmd.GetMethod("TryResolveClaymoreClackerCommand", BindingFlags.Public ||| BindingFlags.Static)
        let okArgs : obj[] = [| box armedOwn; box "soldier-1"; null |]
        Assert.True(tryClacker.Invoke(null, okArgs) :?> bool)
        let c = okArgs.[2] :?> PlayerCommandDto
        Assert.Equal(PlayerCommandKind.UseKitItem, c.Kind)
        Assert.Equal("claymore:detonate", c.TargetId)
        Assert.Equal("soldier-1", c.ActorId)
        Assert.False(tryClacker.Invoke(null, [| box unarmed; box "soldier-1"; null |]) :?> bool)
        Assert.False(tryClacker.Invoke(null, [| box otherOwner; box "soldier-1"; null |]) :?> bool)
        Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

        for h in [ "HandleUseKitClaymoreTripwire"; "HandleUseKitClaymoreCommand"; "HandleUseKitClacker" ] do
            Assert.NotNull(cmd.GetMethod(h, BindingFlags.Public ||| BindingFlags.Instance)))

[<Fact>]
let ``Claymore_targeting_respects_3m_range_cancel_and_G_key_unchanged`` () =
    let snap = snapOf (scenario 1)
    withStayBehindAssembly (fun repoRoot asm ->
        let cmd = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let kindType = cmd.GetNestedType("OrdnanceTargetKind", BindingFlags.Public)
        let range = cmd.GetMethod("ResolveOrdnanceThrowRangeMeters", BindingFlags.Public ||| BindingFlags.Static)
        let tryResolve = cmd.GetMethod("TryResolveOrdnanceThrowCommand", BindingFlags.Public ||| BindingFlags.Static)
        let cursor = cmd.GetMethod("ResolveOrdnanceCursorState", BindingFlags.Public ||| BindingFlags.Static)
        for (kindValue, key) in [ (2, "claymore:tripwire"); (3, "claymore:command") ] do
            let kind = Enum.ToObject(kindType, kindValue)
            Assert.Equal(3.0f, range.Invoke(null, [| kind |]) :?> float32)
            let okArgs : obj[] = [| kind; box snap; box "soldier-1"; box (v 0.0f 2.5f); null |]
            Assert.True(tryResolve.Invoke(null, okArgs) :?> bool)
            let c = okArgs.[4] :?> PlayerCommandDto
            Assert.Equal(PlayerCommandKind.UseKitItem, c.Kind)
            Assert.Equal(key, c.TargetId)
            Assert.Equal(2.5f, c.Destination.Z)
            let farArgs : obj[] = [| kind; box snap; box "soldier-1"; box (v 0.0f 3.5f); null |]
            Assert.False(tryResolve.Invoke(null, farArgs) :?> bool)
            let state (p: Vec3) = Convert.ToInt32(cursor.Invoke(null, [| kind; box true; box snap; box "soldier-1"; box true; box p |]))
            Assert.Equal(1, state (v 0.0f 2.5f))
            Assert.Equal(2, state (v 0.0f 3.5f))
            // No Claymores left: not available, cursor default.
            let none = snapOf (scenario 0)
            Assert.Equal(0, Convert.ToInt32(cursor.Invoke(null, [| kind; box true; box none; box "soldier-1"; box true; box (v 0.0f 2.0f) |])))

        // Cancel: right-click and Esc (ClearSelection) both end targeting without a command.
        let inputDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input")
        let controller = (File.ReadAllText(Path.Combine(inputDir, "CommandController.cs"))).Replace("\r\n", "\n")
        Assert.Contains("ShouldCancelOrdnanceTargetingOnInput(_isGrenadeTargetingMode, _ordnanceTargetKind, isEscape: false)", controller)
        Assert.Contains("ShouldCancelOrdnanceTargetingOnInput(_isGrenadeTargetingMode, _ordnanceTargetKind, isEscape: true)", controller)

        // G key priorities unchanged (ISS-2): drone, then Bergens, then frag.
        let resolve = cmd.GetMethod("ResolveGKeyAction", BindingFlags.Public ||| BindingFlags.Static)
        let gAction (isTargeting: bool) = Convert.ToInt32(resolve.Invoke(null, [| box snap; box "soldier-1"; box false; box isTargeting |]))
        Assert.Equal(3, gAction true)
        Assert.Equal(3, gAction false)
        let st = scenario 1
        let noFragState =
            { st with Soldiers = st.Soldiers |> Map.map (fun _ s -> { s with Grenades = 0 }) }
        let noFrag = snapOf noFragState
        let gNoFrag (isTargeting: bool) = Convert.ToInt32(resolve.Invoke(null, [| box noFrag; box "soldier-1"; box false; box isTargeting |]))
        Assert.Equal(0, gNoFrag false)
        Assert.Equal(3, gNoFrag true))


[<Fact>]
let ``Right_click_and_Esc_cancel_smoke_and_claymore_targeting_only_when_targeting`` () =
    withStayBehindAssembly (fun _ asm ->
        let cmd = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let kindType = cmd.GetNestedType("OrdnanceTargetKind", BindingFlags.Public)
        let cancel = cmd.GetMethod("ShouldCancelOrdnanceTargetingOnInput", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(cancel)
        let shouldCancel (kind: int) (targeting: bool) (isEscape: bool) =
            cancel.Invoke(null, [| box targeting; Enum.ToObject(kindType, kind); box isEscape |]) :?> bool
        // Smoke (1), ClaymoreTripwire (2), ClaymoreCommand (3): right-click and Esc both cancel.
        for kind in [ 1; 2; 3 ] do
            Assert.True(shouldCancel kind true false)
            Assert.True(shouldCancel kind true true)
            // Not targeting: nothing to cancel.
            Assert.False(shouldCancel kind false false)
            Assert.False(shouldCancel kind false true)
        // Frag (0): Esc cancels, right-click keeps its existing throw behaviour.
        Assert.False(shouldCancel 0 true false)
        Assert.True(shouldCancel 0 true true)
        Assert.False(shouldCancel 0 false true))
