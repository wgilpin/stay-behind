module StayBehind.Core.Tests.WholeSquadSelectionTests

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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindWholeSquadSelectionTest", isCollectible = true)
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
let ``SquadFormation_computes_distinct_clamped_offsets_and_steps_living_group_to_non_overlapping_positions`` () =
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config
    let snap = Interop.ToSnapshot initial

    // 1. Single soldier gets exact clicked point (zero offset)
    let clickTarget = Vec3.create 4.0f 0.0f -6.0f
    let singleSlot =
        SquadFormation.computeGroupMoveDestinations
            [| GroupMemberOrigin("soldier-1", snap.Soldiers.[0].Position) |]
            clickTarget
            snap.MapBounds

    Assert.Equal(1, singleSlot.Length)
    Assert.Equal("soldier-1", singleSlot.[0].ActorId)
    Assert.Equal(clickTarget, singleSlot.[0].Destination)

    // 2. Boundary-adjacent click with 4 living soldiers stays inside MapBounds with distinct non-overlapping slots (>= 1.5m apart)
    let cornerTarget = Vec3.create (snap.MapBounds.MaxX - 0.2f) 0.0f (snap.MapBounds.MinZ + 0.2f)
    let allOrigins =
        snap.Soldiers
        |> Array.map (fun s -> GroupMemberOrigin(s.Id, s.Position))

    let cornerSlots = SquadFormation.computeGroupMoveDestinations allOrigins cornerTarget snap.MapBounds
    Assert.Equal(4, cornerSlots.Length)
    for i in 0 .. cornerSlots.Length - 1 do
        let d = cornerSlots.[i].Destination
        Assert.InRange(d.X, snap.MapBounds.MinX, snap.MapBounds.MaxX)
        Assert.InRange(d.Z, snap.MapBounds.MinZ, snap.MapBounds.MaxZ)
        for j in i + 1 .. cornerSlots.Length - 1 do
            let sep = Vec3.distance d cornerSlots.[j].Destination
            Assert.True(sep >= 1.5f, $"Expected distinct formation slots (>= 1.5m), got {sep}m between {i} and {j}")

    // 3. ResolveGroupRightClickCommands via StayBehind.dll dispatches MoveSoldier only for selected living soldiers,
    //    and stepping Interop.Step moves all living selected soldiers to non-overlapping arrival positions while 0-HP / unselected hold.
    withStayBehindAssembly (fun _ asm ->
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hitType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let resolveGroup = cmdType.GetMethod("ResolveGroupRightClickCommands", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(hitType)
        Assert.NotNull(resolveGroup)

        let terrainHitCtor =
            hitType.GetConstructor([| typeof<uint32>; typeof<bool>; typeof<bool>; typeof<string>; typeof<string>; typeof<Vec3> |])
        let hitInstance = terrainHitCtor.Invoke([| box 1u; box false; box false; box ""; box ""; box clickTarget |])
        let hitsArray = Array.CreateInstance(hitType, 1)
        hitsArray.SetValue(hitInstance, 0)

        // Down soldier-2 in a modified state to prove 0-HP squadmates are skipped while soldier-4 is unselected
        let stateWithDownedS2 =
            { initial with
                Soldiers =
                    initial.Soldiers
                    |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
        let snapMixed = Interop.ToSnapshot stateWithDownedS2
        let selectedIds : System.Collections.Generic.IReadOnlyList<string> =
            [| "soldier-1"; "soldier-2"; "soldier-3" |] :> _

        let commands =
            resolveGroup.Invoke(null, [| box snapMixed; box selectedIds; box hitsArray |])
            :?> PlayerCommandDto[]

        Assert.Equal(2, commands.Length)
        Assert.All(commands, fun c -> Assert.Equal(PlayerCommandKind.MoveSoldier, c.Kind))
        Assert.Equal<string seq>([ "soldier-1"; "soldier-3" ], commands |> Array.map (fun c -> c.ActorId))
        Assert.True(Vec3.distance commands.[0].Destination commands.[1].Destination >= 1.5f)

        // Step until arrival
        let mutable curState = stateWithDownedS2
        for stepIdx in 0 .. 40 do
            let stepCmds = if stepIdx = 0 then commands else Array.empty
            let curSnap = Interop.ToSnapshot curState
            let steers =
                curSnap.Soldiers
                |> Array.choose (fun s ->
                    if s.Hp > 0 && s.OrderKind = OrderKind.MoveTo then
                        let dir = Vec3.normalize (Vec3.sub s.MoveTarget s.Position)
                        Some { ActorId = s.Id; Steer = dir }
                    else
                        None)
            let res = Interop.Step curState 0.25f stepCmds (SensorSnapshotDto(steers))
            curState <- res.State

        let finalSnap = Interop.ToSnapshot curState
        let s1 = finalSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        let s2 = finalSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
        let s3 = finalSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
        let s4 = finalSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

        Assert.Equal(OrderKind.Hold, s1.OrderKind)
        Assert.Equal(OrderKind.Hold, s3.OrderKind)
        Assert.Equal(commands.[0].Destination, s1.Position)
        Assert.Equal(commands.[1].Destination, s3.Position)
        Assert.True(Vec3.distance s1.Position s3.Position >= 1.5f)
        Assert.Equal(0, s2.Hp)
        Assert.Equal(config.Spawns.[3].Position, s4.Position))

[<Fact>]
let ``Group_selection_selects_living_toggles_shift_click_prunes_casualties_and_cancels_single_operator_modes`` () =
    let repoRoot = findRepoRoot ()
    let projectGodot = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "project.godot"))
    Assert.Contains("select_all_squad=", projectGodot)

    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config
    let stateDownedS3 =
        { initial with
            Soldiers =
                initial.Soldiers
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 })) }
    let snap = Interop.ToSnapshot stateDownedS3

    withStayBehindAssembly (fun _ asm ->
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let pubStatic = BindingFlags.Public ||| BindingFlags.Static
        let pubInst = BindingFlags.Public ||| BindingFlags.Instance

        Assert.NotNull(cmdType.GetProperty("SelectedSoldierIds", pubInst))
        Assert.NotNull(cmdType.GetMethod("SelectAllLivingSoldiers", pubInst))
        Assert.NotNull(cmdType.GetMethod("ToggleSoldierInSelection", pubInst))

        let resolveAll = cmdType.GetMethod("ResolveAllLivingSoldierIds", pubStatic)
        let resolveToggle = cmdType.GetMethod("ResolveToggledSoldierSelection", pubStatic)
        let pruneDead = cmdType.GetMethod("PruneDeadSoldiersFromSelection", pubStatic)
        let shouldCancel = cmdType.GetMethod("ShouldCancelSingleOperatorModesForSelection", pubStatic)
        Assert.NotNull(resolveAll)
        Assert.NotNull(resolveToggle)
        Assert.NotNull(pruneDead)
        Assert.NotNull(shouldCancel)

        // 1. Select all living returns soldier-1, soldier-2, soldier-4 in roster order (skipping 0-HP soldier-3)
        let allLiving = resolveAll.Invoke(null, [| box snap |]) :?> string[]
        Assert.Equal<string seq>([ "soldier-1"; "soldier-2"; "soldier-4" ], allLiving)

        // 2. Shift+LMB toggles living squadmates in/out and ignores 0-HP soldier-3
        let startSel : System.Collections.Generic.IReadOnlyList<string> = [| "soldier-1" |] :> _
        let addedS4 = resolveToggle.Invoke(null, [| box snap; box startSel; box "soldier-4" |]) :?> string[]
        Assert.Equal<string seq>([ "soldier-1"; "soldier-4" ], addedS4)

        let ignoredDead =
            resolveToggle.Invoke(null, [| box snap; box (addedS4 :> System.Collections.Generic.IReadOnlyList<string>); box "soldier-3" |])
            :?> string[]
        Assert.Equal<string seq>([ "soldier-1"; "soldier-4" ], ignoredDead)

        let removedS1 =
            resolveToggle.Invoke(null, [| box snap; box (addedS4 :> System.Collections.Generic.IReadOnlyList<string>); box "soldier-1" |])
            :?> string[]
        Assert.Equal<string seq>([ "soldier-4" ], removedS1)

        // 3. Casualty pruning drops newly downed soldier-2 without clearing surviving soldier-1 and soldier-4
        let preCasualty : System.Collections.Generic.IReadOnlyList<string> = [| "soldier-1"; "soldier-2"; "soldier-4" |] :> _
        let stateAlsoDownedS2 =
            { stateDownedS3 with
                Soldiers =
                    stateDownedS3.Soldiers
                    |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
        let snapAfterCasualty = Interop.ToSnapshot stateAlsoDownedS2
        let pruned = pruneDead.Invoke(null, [| box snapAfterCasualty; box preCasualty |]) :?> string[]
        Assert.Equal<string seq>([ "soldier-1"; "soldier-4" ], pruned)

        // 4. Entering multi-selection (Count > 1), switching soldier, or clearing cancels single-operator modes; identical single selection keeps them
        let singleS1 : System.Collections.Generic.IReadOnlyList<string> = [| "soldier-1" |] :> _
        let multiSel : System.Collections.Generic.IReadOnlyList<string> = [| "soldier-1"; "soldier-2" |] :> _
        let emptySel : System.Collections.Generic.IReadOnlyList<string> = Array.empty<string> :> _
        Assert.False(shouldCancel.Invoke(null, [| box singleS1; box singleS1 |]) :?> bool)
        Assert.True(shouldCancel.Invoke(null, [| box singleS1; box multiSel |]) :?> bool)
        Assert.True(shouldCancel.Invoke(null, [| box singleS1; box emptySel |]) :?> bool))

[<Fact>]
let ``Group_right_click_and_stance_sprint_resolve_group_move_focus_fire_and_nearest_single_operator_actions`` () =
    let config = Interop.DefaultSlice1Config()
    let initial = Interop.CreateSlice1Scenario config

    // Make patrol-1 spotted, soldier-4 downed at (1,0,5), soldier-1 at (-5,0,6) with BoltCutters, soldier-2 at (0,0,6) without tool,
    // soldier-3 moving at (2,0,6), and add a locked wire-fence breach fixture at (-1,0,6) plus a supply crate at (1.5,0,6).
    let wireFixture : TacticalFixture =
        { Id = NodeId "breach-wire-1"
          Kind = TacticalFixtureKind.WireFenceBreach
          Position = Vec3.create -1.0f 0.0f 6.0f
          Label = "Perimeter Wire"
          State = TacticalFixtureState.Locked }
    let crateNode : LootNode =
        { Id = NodeId "crate-1"
          Kind = LootNodeKind.Container
          Position = Vec3.create 1.5f 0.0f 6.0f
          Label = "Supply Crate"
          Contents = [ { Kind = SupplyKind.Rations; Quantity = 1 } ]
          SearchDurationSeconds = 2.0f
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }

    let customState =
        { initial with
            FirstAidKits = 2
            LootNodes = Map.ofList [ NodeId "crate-1", crateNode ]
            TacticalFixtures = Map.ofList [ NodeId "breach-wire-1", wireFixture ]
            Patrol =
                initial.Patrol
                |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with IsSpotted = true; Hp = 100 }))
            Soldiers =
                initial.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create -5.0f 0.0f 6.0f
                        CarryingBergen = false
                        Loadout = { s.Loadout with EntryTool = EntryToolKind.BoltCutters }
                        ActiveOrder = MoveTo (Vec3.create -5.0f 0.0f 0.0f) }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 0.0f 0.0f 6.0f
                        CarryingBergen = false
                        Loadout = { s.Loadout with EntryTool = EntryToolKind.None } }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Position = Vec3.create 2.0f 0.0f 6.0f
                        CarryingBergen = false
                        Loadout = { s.Loadout with EntryTool = EntryToolKind.BoltCutters }
                        ActiveOrder = MoveTo (Vec3.create 2.0f 0.0f 0.0f) }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        Position = Vec3.create 1.8f 0.0f 6.0f })) }
    let snap = Interop.ToSnapshot customState

    withStayBehindAssembly (fun _ asm ->
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let pubStatic = BindingFlags.Public ||| BindingFlags.Static
        let hitType = cmdType.GetNestedType("RightClickHitCandidate", BindingFlags.Public)
        let hitCtor =
            hitType.GetConstructor([| typeof<uint32>; typeof<bool>; typeof<bool>; typeof<string>; typeof<string>; typeof<Vec3> |])
        let mkHits (layer: uint32) (hasLoot: bool) (lootId: string) (actorId: string) (pt: Vec3) =
            let arr = Array.CreateInstance(hitType, 1)
            arr.SetValue(hitCtor.Invoke([| box layer; box false; box hasLoot; box lootId; box actorId; box pt |]), 0)
            arr

        let resolveGroup = cmdType.GetMethod("ResolveGroupRightClickCommands", pubStatic)
        let resolveStance = cmdType.GetMethod("ResolveGroupCycleStanceCommands", pubStatic)
        let resolveProne = cmdType.GetMethod("ResolveGroupToggleProneCommands", pubStatic)
        let resolveSprint = cmdType.GetMethod("ResolveGroupToggleSprintCommands", pubStatic)
        Assert.NotNull(resolveGroup)
        Assert.NotNull(resolveStance)
        Assert.NotNull(resolveProne)
        Assert.NotNull(resolveSprint)

        let selected : System.Collections.Generic.IReadOnlyList<string> =
            [| "soldier-1"; "soldier-2"; "soldier-3"; "soldier-4" |] :> _

        // 1. Right-click spotted patrol-1 -> all 3 living selected soldiers get AttackTarget("patrol-1")
        let patrolHits = mkHits 8u false "" "patrol-1" Vec3.zero
        let atkCmds = resolveGroup.Invoke(null, [| box snap; box selected; box patrolHits |]) :?> PlayerCommandDto[]
        Assert.Equal(3, atkCmds.Length)
        Assert.All(atkCmds, fun c ->
            Assert.Equal(PlayerCommandKind.AttackTarget, c.Kind)
            Assert.Equal("patrol-1", c.TargetId))
        Assert.Equal<string seq>([ "soldier-1"; "soldier-2"; "soldier-3" ], atkCmds |> Array.map (fun c -> c.ActorId))

        // 2. Right-click downed soldier-4 at (1.8,0,6) -> ONLY nearest living selected soldier (soldier-3 at 2.0,0,6) gets Revive
        let downedHits = mkHits 2u false "" "soldier-4" (Vec3.create 1.8f 0.0f 6.0f)
        let revCmds = resolveGroup.Invoke(null, [| box snap; box selected; box downedHits |]) :?> PlayerCommandDto[]
        Assert.Equal(1, revCmds.Length)
        Assert.Equal(PlayerCommandKind.Revive, revCmds.[0].Kind)
        Assert.Equal("soldier-3", revCmds.[0].ActorId)
        Assert.Equal("soldier-4", revCmds.[0].TargetId)

        // 3. Right-click crate-1 at (1.5,0,6) -> ONLY nearest living selected soldier (soldier-3 at 2.0,0,6, dist 0.5m vs soldier-2 at 1.5m) gets Interact
        let crateHits = mkHits 32u true "crate-1" "" (Vec3.create 1.5f 0.0f 6.0f)
        let lootCmds = resolveGroup.Invoke(null, [| box snap; box selected; box crateHits |]) :?> PlayerCommandDto[]
        Assert.Equal(1, lootCmds.Length)
        Assert.Equal(PlayerCommandKind.Interact, lootCmds.[0].Kind)
        Assert.Equal("soldier-3", lootCmds.[0].ActorId)
        Assert.Equal("crate-1", lootCmds.[0].TargetId)

        // 4. Right-click locked wire breach at (-1,0,6) -> soldier-2 at (0,0,6) lacks BoltCutters, so nearest ELIGIBLE carrier (soldier-3 at (2,0,6), dist 3m vs soldier-1 at (-5,0,6), dist 4m) gets Interact
        let breachHits = mkHits 32u true "breach-wire-1" "" (Vec3.create -1.0f 0.0f 6.0f)
        let breachCmds = resolveGroup.Invoke(null, [| box snap; box selected; box breachHits |]) :?> PlayerCommandDto[]
        Assert.Equal(1, breachCmds.Length)
        Assert.Equal(PlayerCommandKind.Interact, breachCmds.[0].Kind)
        Assert.Equal("soldier-3", breachCmds.[0].ActorId)
        Assert.Equal("breach-wire-1", breachCmds.[0].TargetId)

        // 5. Group C (stance), X (prone), and Shift (sprint) resolve across eligible living selected soldiers
        let stanceCmds = resolveStance.Invoke(null, [| box snap; box selected |]) :?> PlayerCommandDto[]
        Assert.Equal(3, stanceCmds.Length)
        Assert.All(stanceCmds, fun c ->
            Assert.Equal(PlayerCommandKind.SetStance, c.Kind)
            Assert.Equal("Kneeling", c.TargetId))

        let proneCmds = resolveProne.Invoke(null, [| box snap; box selected |]) :?> PlayerCommandDto[]
        Assert.Equal(3, proneCmds.Length)
        Assert.All(proneCmds, fun c ->
            Assert.Equal(PlayerCommandKind.SetStance, c.Kind)
            Assert.Equal("Prone", c.TargetId))

        // Only soldier-1 and soldier-3 have OrderKind != Hold (MoveTo), so Shift sprints those 2
        let sprintCmds = resolveSprint.Invoke(null, [| box snap; box selected |]) :?> PlayerCommandDto[]
        Assert.Equal(2, sprintCmds.Length)
        Assert.Equal<string seq>([ "soldier-1"; "soldier-3" ], sprintCmds |> Array.map (fun c -> c.ActorId))
        Assert.All(sprintCmds, fun c ->
            Assert.Equal(PlayerCommandKind.SetSprint, c.Kind)
            Assert.Equal("true", c.TargetId)))

[<Fact>]
let ``ActorPresenter_and_TacticalHud_render_multi_rings_roster_button_and_group_card_without_BoxMesh_or_mouse_filter_regressions`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let presentationDir = Path.Combine(gameDir, "Scripts", "Presentation")
    let inputDir = Path.Combine(gameDir, "Scripts", "Input")

    // 1. Source invariants: zero BoxMesh and every partial strictly < 600 lines
    for file in Array.concat
        [| Directory.GetFiles(presentationDir, "ActorPresenter*.cs")
           Directory.GetFiles(presentationDir, "TacticalHud*.cs")
           Directory.GetFiles(inputDir, "CommandController*.cs") |] do
        let text = File.ReadAllText(file)
        let lines = File.ReadAllLines(file).Length
        Assert.False(text.Contains("BoxMesh"), $"BoxMesh forbidden in {Path.GetFileName(file)}")
        Assert.True(lines < 600, $"Expected {Path.GetFileName(file)} < 600 lines, got {lines}")

    // 2. TacticalHud.tscn declares SelectAllSquadButton (mouse_filter = 0, focus_mode = 0), TAB All Squad in ControlLegendLabel,
    //    and keeps every non-button Control at mouse_filter = 2
    let hudTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    Assert.Contains("TAB All Squad", hudTscn)
    let nodeRx = System.Text.RegularExpressions.Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let mutable foundSelectAllBtn = false
    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    for m in nodeRx.Matches(hudTscn) do
        let name = m.Groups.[1].Value
        let nType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if name = "SelectAllSquadButton" then
            foundSelectAllBtn <- true
            Assert.Equal("Button", nType)
            Assert.Contains("mouse_filter = 0", body)
            Assert.Contains("focus_mode = 0", body)
        elif nType = "Button" then
            Assert.Contains("mouse_filter = 0", body)
        elif not (nonControlTypes.Contains(nType)) then
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {name} ({nType}) must set mouse_filter = 2")
    Assert.True(foundSelectAllBtn, "Expected SelectAllSquadButton in TacticalHud.tscn")

    // 3. Reflection on ActorPresenter & TacticalHud multi-ring + roster highlight + group card summary
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config
    let stateDownedS3 =
        { initial with
            Soldiers =
                initial.Soldiers
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 })) }
    let snap = Interop.ToSnapshot stateDownedS3

    withStayBehindAssembly (fun _ asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let pubStatic = BindingFlags.Public ||| BindingFlags.Static
        let pubInst = BindingFlags.Public ||| BindingFlags.Instance

        Assert.NotNull(actorType.GetMethod("SetSelectedSoldiers", pubInst))
        let shouldShowRing = actorType.GetMethod("ShouldShowSelectionRing", pubStatic)
        Assert.NotNull(shouldShowRing)

        let selected : System.Collections.Generic.IReadOnlyList<string> =
            [| "soldier-1"; "soldier-2"; "soldier-3" |] :> _

        Assert.True(shouldShowRing.Invoke(null, [| box snap; box selected; box "soldier-1" |]) :?> bool)
        Assert.True(shouldShowRing.Invoke(null, [| box snap; box selected; box "soldier-2" |]) :?> bool)
        Assert.False(shouldShowRing.Invoke(null, [| box snap; box selected; box "soldier-3" |]) :?> bool) // 0 HP
        Assert.False(shouldShowRing.Invoke(null, [| box snap; box selected; box "soldier-4" |]) :?> bool) // unselected

        let isRosterSel = hudType.GetMethod("IsRosterSoldierSelected", pubStatic)
        let buildGroupCard = hudType.GetMethod("BuildGroupSelectionCardState", pubStatic)
        let formatRosterRow = hudType.GetMethod("FormatSquadRosterRowText", pubStatic)
        Assert.NotNull(isRosterSel)
        Assert.NotNull(buildGroupCard)
        Assert.NotNull(formatRosterRow)

        Assert.True(isRosterSel.Invoke(null, [| box selected; box "soldier-1" |]) :?> bool)
        Assert.True(isRosterSel.Invoke(null, [| box selected; box "soldier-2" |]) :?> bool)
        Assert.False(isRosterSel.Invoke(null, [| box selected; box "soldier-4" |]) :?> bool)

        let row1 = formatRosterRow.Invoke(null, [| box snap.Soldiers.[0]; box true; box "" |]) :?> string
        let row2 = formatRosterRow.Invoke(null, [| box snap.Soldiers.[1]; box true; box "" |]) :?> string
        Assert.StartsWith(">", row1)
        Assert.StartsWith(">", row2)

        // Group card state for 2 living selected soldiers: visible, SQUAD SELECTED header, SelectedKitBar hidden
        let groupCard = buildGroupCard.Invoke(null, [| box snap; box selected |])
        let cardType = groupCard.GetType()
        Assert.True(cardType.GetProperty("IsVisible").GetValue(groupCard) :?> bool)
        Assert.False(cardType.GetProperty("IsKitBarVisible").GetValue(groupCard) :?> bool)
        let header = cardType.GetProperty("HeaderText").GetValue(groupCard) :?> string
        Assert.Contains("SQUAD SELECTED", header)
        Assert.Contains("2", header)

        // Single living soldier falls back (group card IsVisible = false so single-soldier card + kit bar take over)
        let singleSel : System.Collections.Generic.IReadOnlyList<string> = [| "soldier-1" |] :> _
        let singleCard = buildGroupCard.Invoke(null, [| box snap; box singleSel |])
        Assert.False(cardType.GetProperty("IsVisible").GetValue(singleCard) :?> bool))
