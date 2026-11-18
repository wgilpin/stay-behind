module StayBehind.Core.Tests.SabotageBridgeHudTests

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

let private mastId = NodeId Sabotage.RelayMastPe8FixtureId
let private rackId = NodeId Sabotage.RelayRackThermiteFixtureId
let private genId = NodeId "generator-1"

let private scenario (pe8: int) (thermite: int) : SimulationState =
    let cfg : Slice1ScenarioConfigDto =
        { Interop.DefaultSlice1Config() with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Soldiers = [| ({ Id = "soldier-1"; Position = v 0.0f 0.0f } : SoldierSpawnDto) |]
            Patrol = Array.empty }
    let st = Interop.CreateSlice1Scenario cfg
    { st with
        Soldiers =
            st.Soldiers
            |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with DelayPe8Charges = pe8; ThermiteCharges = thermite } }) }

let private withFixture (id: NodeId) (kind: TacticalFixtureKind) (pos: Vec3) (state: SimulationState) =
    let fixture = Sabotage.createInitialFixture id kind pos "Test Fixture"
    { state with TacticalFixtures = Map.add id fixture state.TacticalFixtures }

let private withFixtureState (id: NodeId) (fs: TacticalFixtureState) (state: SimulationState) =
    { state with TacticalFixtures = state.TacticalFixtures |> Map.map (fun k f -> if k = id then { f with State = fs } else f) }

let private snapOf (st: SimulationState) = (Interop.Step st 0.0f Array.empty emptySensors).Snapshot

let private s1 (snap: SimulationSnapshotDto) = snap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")

[<Fact>]
let ``Snapshot_exposes_fixture_states_timers_and_soldier_charges`` () =
    let st =
        scenario 2 1
        |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
        |> withFixture rackId TacticalFixtureKind.InteriorThermiteTarget (v 3.0f 0.0f)
        |> withFixture genId TacticalFixtureKind.ExteriorPe8Target (v 4.0f 0.0f)
        |> withFixture (NodeId "vehicle-1") TacticalFixtureKind.ExteriorPe8Target (v 5.0f 0.0f)
        |> withFixtureState mastId (DelayArmed 42.5f)
        |> withFixtureState rackId (BurningThermite 3.0f)
        |> withFixtureState genId DestroyedBlast
        |> withFixtureState (NodeId "vehicle-1") DestroyedSilent
    let snap = snapOf st
    let byId (id: string) = snap.TacticalFixtures |> Array.find (fun f -> f.Id = id)
    Assert.Equal(TacticalFixtureStateKind.DelayArmed, (byId Sabotage.RelayMastPe8FixtureId).State)
    Assert.Equal(42.5f, (byId Sabotage.RelayMastPe8FixtureId).TimerRemainingSeconds)
    Assert.Equal(TacticalFixtureStateKind.BurningThermite, (byId Sabotage.RelayRackThermiteFixtureId).State)
    Assert.Equal(3.0f, (byId Sabotage.RelayRackThermiteFixtureId).TimerRemainingSeconds)
    Assert.Equal(TacticalFixtureStateKind.DestroyedBlast, (byId "generator-1").State)
    Assert.Equal(TacticalFixtureStateKind.DestroyedSilent, (byId "vehicle-1").State)
    Assert.Equal(0.0f, (byId "generator-1").TimerRemainingSeconds)
    Assert.Equal(2, (s1 snap).DelayPe8Charges)
    Assert.Equal(1, (s1 snap).ThermiteCharges)
    Assert.True(snap.IsRelayRigged)
    // CanRigRelay follows the core: mast intact + PE8 carried.
    let intact = scenario 1 0 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
    Assert.True((snapOf intact).CanRigRelay)
    Assert.Equal(SabotageFixtures.canRigRelay intact, (snapOf intact).CanRigRelay)
    Assert.False((snapOf intact).IsRelayRigged)
    let noCharge = scenario 0 0 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
    Assert.False((snapOf noCharge).CanRigRelay)

[<Fact>]
let ``SimEventKind_appends_26_to_28_after_ClaymoreDetonated_and_events_map`` () =
    Assert.Equal(25, int SimEventKind.ClaymoreDetonated)
    Assert.Equal(26, int SimEventKind.Pe8Armed)
    Assert.Equal(27, int SimEventKind.ThermiteStarted)
    Assert.Equal(28, int SimEventKind.FixtureDestroyed)
    let armed =
        Interop.Step
            (scenario 1 0 |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f))
            0.0f
            [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", v 2.0f 0.0f) |]
            emptySensors
    let a = armed.Events |> Array.find (fun e -> e.Kind = SimEventKind.Pe8Armed)
    Assert.Equal(Sabotage.RelayMastPe8FixtureId, a.TargetId)
    Assert.Equal(2.0f, a.Position.X)
    Assert.Equal(AcousticTier.MeleeSilent, a.AcousticTier)

    let started =
        Interop.Step
            (scenario 0 1 |> withFixture rackId TacticalFixtureKind.InteriorThermiteTarget (v 2.0f 0.0f))
            0.0f
            [| PlayerCommandDto.UseKitItemAt("soldier-1", "thermite", v 2.0f 0.0f) |]
            emptySensors
    let t = started.Events |> Array.find (fun e -> e.Kind = SimEventKind.ThermiteStarted)
    Assert.Equal(Sabotage.RelayRackThermiteFixtureId, t.TargetId)
    Assert.Equal(AcousticTier.MeleeSilent, t.AcousticTier)

    let blast =
        Interop.Step
            (scenario 0 0
             |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
             |> withFixtureState mastId (DelayArmed 0.05f))
            0.1f
            Array.empty
            emptySensors
    let b = blast.Events |> Array.find (fun e -> e.Kind = SimEventKind.FixtureDestroyed)
    Assert.Equal(Sabotage.RelayMastPe8FixtureId, b.TargetId)
    Assert.Equal(AcousticTier.LoudUnsuppressed, b.AcousticTier)

    let burnt =
        Interop.Step
            (scenario 0 0
             |> withFixture rackId TacticalFixtureKind.InteriorThermiteTarget (v 2.0f 0.0f)
             |> withFixtureState rackId (BurningThermite 0.05f))
            0.1f
            Array.empty
            emptySensors
    let d = burnt.Events |> Array.find (fun e -> e.Kind = SimEventKind.FixtureDestroyed)
    Assert.Equal(AcousticTier.MeleeSilent, d.AcousticTier)

[<Fact>]
let ``Kit_bar_shows_pe8_and_thermite_buttons_and_dispatches_UseKitItemAt`` () =
    let both = snapOf (scenario 1 1)
    let pe8Only = snapOf (scenario 2 0)
    let thermOnly = snapOf (scenario 0 3)
    let none = snapOf (scenario 0 0)
    withStayBehindAssembly (fun repoRoot asm ->
        let tscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn"))
        for n in [ "KitPe8Button"; "KitThermiteButton" ] do
            let m = Text.RegularExpressions.Regex("[[]node name=\"" + n + "\" type=\"Button\"[^\\]]*[\\]]([\\s\\S]*?)(?=\\n[[]node |\\z)").Match(tscn)
            Assert.True(m.Success, "Expected " + n + " in TacticalHud.tscn")
            Assert.Contains("mouse_filter = 0", m.Value)
        Assert.DoesNotContain("BoxMesh", tscn)

        let hud = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let pe8Vis = hud.GetMethod("ShouldShowKitPe8Button", flags)
        let thermVis = hud.GetMethod("ShouldShowKitThermiteButton", flags)
        let show (m: MethodInfo) (snap: SimulationSnapshotDto) = m.Invoke(null, [| box (s1 snap) |]) :?> bool
        Assert.True(show pe8Vis both)
        Assert.True(show thermVis both)
        Assert.True(show pe8Vis pe8Only)
        Assert.False(show thermVis pe8Only)
        Assert.False(show pe8Vis thermOnly)
        Assert.True(show thermVis thermOnly)
        Assert.False(show pe8Vis none)
        Assert.False(show thermVis none)
        Assert.Equal("PE8 x2", hud.GetMethod("FormatKitPe8ButtonText", flags).Invoke(null, [| box (s1 pe8Only) |]) :?> string)
        Assert.Equal("THERMITE x3", hud.GetMethod("FormatKitThermiteButtonText", flags).Invoke(null, [| box (s1 thermOnly) |]) :?> string)

        let cmd = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let kindType = cmd.GetNestedType("OrdnanceTargetKind", BindingFlags.Public)
        let range = cmd.GetMethod("ResolveOrdnanceThrowRangeMeters", flags)
        let tryResolve = cmd.GetMethod("TryResolveOrdnanceThrowCommand", flags)
        let cursor = cmd.GetMethod("ResolveOrdnanceCursorState", flags)
        let cancel = cmd.GetMethod("ShouldCancelOrdnanceTargetingOnInput", flags)
        for (kindValue, key, snap) in [ (4, "pe8", pe8Only); (5, "thermite", thermOnly) ] do
            let kind = Enum.ToObject(kindType, kindValue)
            Assert.Equal(3.0f, range.Invoke(null, [| kind |]) :?> float32)
            let okArgs : obj[] = [| kind; box snap; box "soldier-1"; box (v 0.0f 2.5f); null |]
            Assert.True(tryResolve.Invoke(null, okArgs) :?> bool)
            let c = okArgs.[4] :?> PlayerCommandDto
            Assert.Equal(PlayerCommandKind.UseKitItem, c.Kind)
            Assert.Equal(key, c.TargetId)
            Assert.Equal(2.5f, c.Destination.Z)
            Assert.False(tryResolve.Invoke(null, [| kind; box snap; box "soldier-1"; box (v 0.0f 3.5f); null |]) :?> bool)
            let state (p: Vec3) = Convert.ToInt32(cursor.Invoke(null, [| kind; box true; box snap; box "soldier-1"; box true; box p |]))
            Assert.Equal(1, state (v 0.0f 2.5f))
            Assert.Equal(2, state (v 0.0f 3.5f))
            Assert.Equal(0, Convert.ToInt32(cursor.Invoke(null, [| kind; box true; box none; box "soldier-1"; box true; box (v 0.0f 2.0f) |])))
            // Cancel: right-click and Esc end sabotage targeting; not targeting means nothing to cancel.
            Assert.True(cancel.Invoke(null, [| box true; kind; box false |]) :?> bool)
            Assert.True(cancel.Invoke(null, [| box true; kind; box true |]) :?> bool)
            Assert.False(cancel.Invoke(null, [| box false; kind; box true |]) :?> bool)

        Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)
        for h in [ "HandleUseKitPe8"; "HandleUseKitThermite" ] do
            Assert.NotNull(cmd.GetMethod(h, BindingFlags.Public ||| BindingFlags.Instance)))

[<Fact>]
let ``Relay_objective_text_covers_both_modes`` () =
    let relay (pe8: int) (thermite: int) =
        let node : LootNode = Logistics.createCommsRelayNode ()
        { scenario pe8 thermite with RaidSite = RoadsideRelay; LootNodes = Map.ofList [ node.Id, node ] }
        |> withFixture mastId TacticalFixtureKind.ExteriorPe8Target (v 2.0f 0.0f)
        |> withFixture rackId TacticalFixtureKind.InteriorThermiteTarget (v 3.0f 0.0f)
    withStayBehindAssembly (fun _ asm ->
        let hud = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let fmt (st: SimulationState) =
            hud.GetMethod("FormatRelayObjectiveText", BindingFlags.Public ||| BindingFlags.Static).Invoke(null, [| box (snapOf st) |]) :?> string
        let ready = fmt (relay 1 0)
        let readyThermite = fmt (relay 0 1)
        let armed = fmt (relay 1 0 |> withFixtureState mastId (DelayArmed 41.2f))
        let burning = fmt (relay 0 1 |> withFixtureState rackId (BurningThermite 3.0f))
        let destroyed = fmt (relay 0 0 |> withFixtureState mastId DestroyedBlast)
        let destroyedRack = fmt (relay 0 0 |> withFixtureState rackId DestroyedSilent)
        let noCharge = fmt (relay 0 0)
        Assert.Equal("RELAY: READY — PLANT CHARGE", ready)
        Assert.Equal(ready, readyThermite)
        Assert.Equal("RELAY: PE8 ARMED 42s — EXTRACT!", armed)
        Assert.Equal("RELAY: THERMITE BURNING — EXTRACT!", burning)
        Assert.Equal("RELAY: DESTROYED — EXTRACT!", destroyed)
        Assert.Equal(destroyed, destroyedRack)
        Assert.Equal("RELAY: NO CHARGE CARRIED", noCharge)
        Assert.Equal(5, [ ready; armed; burning; destroyed; noCharge ] |> List.distinct |> List.length)
        for stale in [ "NEED DEMO"; "RIG CHARGES" ] do
            Assert.DoesNotContain(stale, String.Join("|", [ ready; armed; burning; destroyed; noCharge ]))
        // Relay-less raids stay silent.
        Assert.Equal("", hud.GetMethod("FormatRelayObjectiveText").Invoke(null, [| box (snapOf (scenario 1 1)) |]) :?> string))

[<Fact>]
let ``Sabotage_presenter_and_audio_cues_build_without_BoxMesh`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let dir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
        let audio = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let build = audio.GetMethod("BuildCovertProceduralPcm16Data", flags)
        for key in [ "sfx_pe8_arm"; "sfx_thermite_hiss"; "sfx_fixture_blast"; "sfx_fixture_collapse" ] do
            let pcm = build.Invoke(null, [| box key |]) :?> byte[]
            Assert.True(pcm.Length > 0, $"{key} must synthesise a non-empty byte[]")
            Assert.True(pcm |> Array.exists (fun b -> b <> 0uy), $"{key} must not be silent")

        let resolve = audio.GetMethod("TryResolveActionOrStingCue", flags)
        let resolveKind (kind: SimEventKind) (tier: AcousticTier) =
            let ev : SimEventDto =
                { Kind = kind
                  ActorId = "soldier-1"
                  TargetId = "relay-mast-pe8"
                  Position = Vec3.create 0.0f 0.0f 0.0f
                  TargetPosition = Vec3.create 0.0f 0.0f 0.0f
                  Hit = true
                  Damage = 0
                  RemainingHp = 0
                  AcousticTier = tier }
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolve.Invoke(null, args) :?> bool
            ok, args.[1] :?> string, args.[2] :?> bool
        Assert.Equal((true, "sfx_pe8_arm", false), resolveKind SimEventKind.Pe8Armed AcousticTier.MeleeSilent)
        Assert.Equal((true, "sfx_thermite_hiss", false), resolveKind SimEventKind.ThermiteStarted AcousticTier.MeleeSilent)
        Assert.Equal((true, "sfx_fixture_blast", false), resolveKind SimEventKind.FixtureDestroyed AcousticTier.LoudUnsuppressed)
        Assert.Equal((true, "sfx_fixture_collapse", false), resolveKind SimEventKind.FixtureDestroyed AcousticTier.MeleeSilent)
        // Existing cues unchanged.
        Assert.Equal((true, "sfx_claymore_blast", false), resolveKind SimEventKind.ClaymoreDetonated AcousticTier.LoudUnsuppressed)

        // Fixture look resolver.
        let actor = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let look = actor.GetMethod("ResolveSabotageFixtureLook", flags)
        let lookOf (s: TacticalFixtureStateKind) = look.Invoke(null, [| box s |]) :?> string
        Assert.Equal("armed", lookOf TacticalFixtureStateKind.DelayArmed)
        Assert.Equal("burning", lookOf TacticalFixtureStateKind.BurningThermite)
        Assert.Equal("wrecked", lookOf TacticalFixtureStateKind.DestroyedBlast)
        Assert.Equal("wrecked", lookOf TacticalFixtureStateKind.DestroyedSilent)
        Assert.Equal("", lookOf TacticalFixtureStateKind.Intact)
        Assert.Equal("", lookOf TacticalFixtureStateKind.Locked)

        // No BoxMesh text anywhere in presenters; partial counts and size caps kept.
        for file in Directory.GetFiles(dir, "ActorPresenter*.cs") do
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(file))
        Assert.Equal(3, Directory.GetFiles(dir, "AmbienceAndUiAudioPresenter*.cs").Length)
        Assert.Equal(2, Directory.GetFiles(dir, "ThreatAudioPresenter*.cs").Length)
        for name in [ "ActorPresenter.Sabotage.cs"; "TacticalHud.KitBarSabotage.cs"; "CombatAudioPresenter.CovertCues.cs" ] do
            let path = Directory.GetFiles(repoRoot, name, SearchOption.AllDirectories) |> Array.find (fun p -> not (p.Contains "/.godot/"))
            Assert.True(File.ReadAllLines(path).Length <= 400, $"{name} must stay under 400 lines"))
