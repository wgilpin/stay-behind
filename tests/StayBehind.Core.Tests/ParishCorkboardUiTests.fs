module StayBehind.Core.Tests.ParishCorkboardUiTests

open System
open System.Diagnostics
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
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

let private prop<'T> (name: string) (target: obj) : 'T =
    let p = target.GetType().GetProperty(name, BindingFlags.Public ||| BindingFlags.Instance)
    Assert.NotNull(p)
    p.GetValue(target) :?> 'T

[<Fact>]
let ``Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations`` () =
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    withStayBehindAssembly (fun repoRoot asm ->
        let presDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")

        // AC-5: Phase 03 C# files stay < 400 lines, zero BoxMesh, and HideoutScreenController*.cs stays clean
        for csFile in [ "CorkboardLayoutModel.cs"; "ObCorkboardControl.cs"; "HideoutScreenController.Corkboard.cs" ] do
            let path = Path.Combine(presDir, csFile)
            Assert.True(File.Exists(path), $"Expected {csFile} at {path}")
            let lines = File.ReadAllLines(path)
            Assert.True(lines.Length < 400, $"Expected {csFile} < 400 lines, found {lines.Length}")
            let text = String.Join("\n", lines)
            Assert.DoesNotContain("BoxMesh", text, StringComparison.OrdinalIgnoreCase)

        for csFile in
            [ "HideoutScreenController.cs"
              "HideoutScreenController.Bindings.cs"
              "HideoutScreenController.Formatting.cs"
              "HideoutScreenController.Parish.cs"
              "HideoutScreenController.Corkboard.cs" ] do
            let path = Path.Combine(presDir, csFile)
            Assert.True(File.Exists(path), $"Expected {csFile} at {path}")
            let lines = File.ReadAllLines(path)
            Assert.True(lines.Length < 600, $"Expected {csFile} < 600 lines, found {lines.Length}")
            let text = String.Join("\n", lines)
            Assert.DoesNotContain("ChangeSceneToFile", text)
            Assert.DoesNotContain("FarmsteadScenePath", text)
            Assert.DoesNotContain("RoadsideRelayScenePath", text)
            Assert.DoesNotContain("res://Scenes/", text)

        let corkboardControlType = asm.GetType("StayBehind.Presentation.ObCorkboardControl", true)
        let hideoutControllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", true)
        let inspectorType = asm.GetType("StayBehind.Presentation.CorkboardInspectorState", true)

        // No overloaded public declared methods on ObCorkboardControl or new HideoutScreenController helpers
        let corkboardDuplicates =
            corkboardControlType.GetMethods(BindingFlags.Public ||| BindingFlags.Static ||| BindingFlags.Instance ||| BindingFlags.DeclaredOnly)
            |> Array.countBy (fun m -> m.Name)
            |> Array.filter (fun (_, c) -> c > 1)
        Assert.Empty(corkboardDuplicates)

        let flags = BindingFlags.Public ||| BindingFlags.Static
        let shouldShow = hideoutControllerType.GetMethod("ShouldShowCorkboardPanel", flags)
        let resolveVhf = hideoutControllerType.GetMethod("ResolveVhfLureButtonState", flags)
        let formatIntel = hideoutControllerType.GetMethod("FormatCorkboardIntelBarText", flags)
        Assert.NotNull(shouldShow)
        Assert.NotNull(resolveVhf)
        Assert.NotNull(formatIntel)

        Assert.True(shouldShow.Invoke(null, [| box true |]) :?> bool)
        Assert.False(shouldShow.Invoke(null, [| box false |]) :?> bool)

        // AC-3: Button label & enabled state across all four VHF lure states
        let mkSnap avail armed consumed =
            SabotageGraphSnapshotDto(true, 1u, 7, 0, false, false, Array.empty, Array.empty, Array.empty, avail, armed, consumed)

        let locked = resolveVhf.Invoke(null, [| box (mkSnap false false false) |])
        let ready = resolveVhf.Invoke(null, [| box (mkSnap true false false) |])
        let armed = resolveVhf.Invoke(null, [| box (mkSnap true true false) |])
        let consumed = resolveVhf.Invoke(null, [| box (mkSnap false false true) |])

        Assert.False(prop<bool> "IsEnabled" locked)
        Assert.False(prop<bool> "IsArmed" locked)
        Assert.Equal("VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)", prop<string> "Label" locked)

        Assert.True(prop<bool> "IsEnabled" ready)
        Assert.False(prop<bool> "IsArmed" ready)
        Assert.Equal("ARM VHF QRF LURE", prop<string> "Label" ready)

        Assert.True(prop<bool> "IsEnabled" armed)
        Assert.True(prop<bool> "IsArmed" armed)
        Assert.Equal("VHF QRF LURE: ARMED (NEXT SORTIE)", prop<string> "Label" armed)

        Assert.False(prop<bool> "IsEnabled" consumed)
        Assert.False(prop<bool> "IsArmed" consumed)
        Assert.Equal("VHF QRF LURE: EXPENDED", prop<string> "Label" consumed)

        let emptyInspector = Activator.CreateInstance(inspectorType)
        let defaultText = formatIntel.Invoke(null, [| emptyInspector |]) :?> string
        Assert.False(String.IsNullOrWhiteSpace(defaultText))

        let hasCardProp = inspectorType.GetProperty("HasCard")
        let summaryProp = inspectorType.GetProperty("SummaryText")
        let activeInspector = Activator.CreateInstance(inspectorType)
        hasCardProp.SetValue(activeInspector, true)
        summaryProp.SetValue(activeInspector, "Signal Cipher Ledger [VERIFIED] — Cottage: Intercepted cipher key.")
        let activeText = formatIntel.Invoke(null, [| activeInspector |]) :?> string
        Assert.Contains("Signal Cipher Ledger", activeText))

[<Fact>]
let ``Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_hideout_corkboard_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

var _hideout: Control = null

func _fail(msg: String) -> void:
	printerr("HIDEOUT_CORKBOARD_FAIL: " + msg)
	quit(1)

func _assert_no_box_mesh_recursive(node: Node, label: String) -> bool:
	if node is MeshInstance3D:
		var mi: MeshInstance3D = node as MeshInstance3D
		if mi.mesh != null and mi.mesh.get_class() == "BoxMesh":
			_fail(label + " contained forbidden BoxMesh on " + mi.name)
			return false
	for child: Node in node.get_children():
		if not _assert_no_box_mesh_recursive(child, label):
			return false
	return true

func _initialize() -> void:
	var packed: PackedScene = ResourceLoader.load("res://Scenes/Ui/HideoutScreen.tscn") as PackedScene
	if packed == null:
		call_deferred("_fail", "Failed to load res://Scenes/Ui/HideoutScreen.tscn")
		return
	_hideout = packed.instantiate() as Control
	if _hideout == null:
		call_deferred("_fail", "Failed to instantiate HideoutScreen.tscn as Control")
		return
	get_root().add_child(_hideout)
	call_deferred("_run_checks")

func _run_checks() -> void:
	if _hideout == null:
		_fail("HideoutScreen instance missing")
		return
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	for req_session_method: String in [
		"StartLegacyOperationForTest",
		"StartParishOperationForTest",
		"FoldParishRaidCollectingNodeForTest",
		"GetSabotageGraphStateForTest"
	]:
		if not session.has_method(req_session_method):
			_fail("OperationSession missing helper method: " + req_session_method)
			return

	for req_hideout_method: String in [
		"GetCorkboardUiSummaryForTest",
		"SelectCorkboardCardForTest",
		"GetArmVhfLureButtonForTest"
	]:
		if not _hideout.has_method(req_hideout_method):
			_fail("HideoutScreenController missing helper method: " + req_hideout_method)
			return

	if not _assert_no_box_mesh_recursive(_hideout, "HideoutScreen"):
		return

	await process_frame

	# 1. AC-2: Legacy non-parish operation hides corkboard panel and VHF lure button
	if not bool(session.call("StartLegacyOperationForTest")):
		_fail("StartLegacyOperationForTest returned false")
		return
	await process_frame

	var legacy_summary: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if not bool(legacy_summary.get("mounted", false)):
		_fail("Expected CorkboardPanel mounted on HideoutScreen, got " + str(legacy_summary))
		return
	if bool(legacy_summary.get("panel_visible", true)):
		_fail("Expected CorkboardPanel hidden on legacy operation, got " + str(legacy_summary))
		return
	if bool(legacy_summary.get("vhf_button_visible", true)):
		_fail("Expected ArmVhfLureButton hidden on legacy operation, got " + str(legacy_summary))
		return

	# 2. AC-1, AC-2, AC-3, AC-4: Parish operation mounts visible corkboard with cards, yarn, countdown, and locked VHF button
	if not bool(session.call("StartParishOperationForTest", 101)):
		_fail("StartParishOperationForTest(101) returned false")
		return
	await process_frame

	var parish_summary: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if not bool(parish_summary.get("panel_visible", false)):
		_fail("Expected CorkboardPanel visible on parish operation: " + str(parish_summary))
		return
	if not bool(parish_summary.get("vhf_button_visible", false)):
		_fail("Expected ArmVhfLureButton visible on parish operation: " + str(parish_summary))
		return
	if not bool(parish_summary.get("vhf_button_disabled", false)):
		_fail("Expected ArmVhfLureButton disabled on Day 1 before radio intel: " + str(parish_summary))
		return
	if String(parish_summary.get("vhf_button_text", "")) != "VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)":
		_fail("Unexpected Day 1 VHF button text: " + str(parish_summary))
		return
	if int(parish_summary.get("card_count", 0)) <= 0:
		_fail("Expected non-empty card_count on parish corkboard: " + str(parish_summary))
		return
	if int(parish_summary.get("yarn_count", 0)) <= 0:
		_fail("Expected non-empty yarn_count on parish corkboard: " + str(parish_summary))
		return
	var countdown: String = String(parish_summary.get("countdown_summary", ""))
	if countdown.find("NIGHTS LEFT: 7/7") == -1:
		_fail("Expected NIGHTS LEFT: 7/7 in countdown_summary, got: " + countdown)
		return

	# 3. AC-1, AC-4: Programmatically selecting a card updates intel note label and highlighted POI sector cards
	var target_card_id: String = String(parish_summary.get("first_card_id", ""))
	if target_card_id == "":
		_fail("Expected non-empty first_card_id on parish corkboard")
		return
	var selected_summary: Dictionary = _hideout.call("SelectCorkboardCardForTest", target_card_id) as Dictionary
	await process_frame
	selected_summary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if String(selected_summary.get("selected_node_id", "")) != target_card_id:
		_fail("Expected selected_node_id == " + target_card_id + ", got " + str(selected_summary))
		return
	var highlighted: Array = selected_summary.get("highlighted_node_ids", []) as Array
	if highlighted.size() == 0 or not highlighted.has(target_card_id):
		_fail("Expected highlighted_node_ids to include " + target_card_id + ", got " + str(highlighted))
		return
	var intel_note: String = String(selected_summary.get("intel_note_text", ""))
	if intel_note == "" or intel_note.find("SELECT OR HOVER") != -1:
		_fail("Expected intel_note_text to update for selected card, got: " + intel_note)
		return

	var all_cards: Array = selected_summary.get("all_card_ids", []) as Array
	if not all_cards.has("crown-headworks"):
		_fail("Expected crown-headworks among visible corkboard cards: " + str(all_cards))
		return
	var hq_selected: Dictionary = _hideout.call("SelectCorkboardCardForTest", "crown-headworks") as Dictionary
	var hq_highlighted: Array = hq_selected.get("highlighted_node_ids", []) as Array
	if hq_highlighted.size() < 2 or not hq_highlighted.has("crown-headworks"):
		_fail("Expected multi-card POI sector highlight for crown-headworks, got: " + str(hq_highlighted))
		return

	# 4. AC-3, AC-4: Unlock VHF lure via sortie collecting intel-cipher-clue, then press button to arm
	if not bool(session.call("FoldParishRaidCollectingNodeForTest", "intel-cipher-clue")):
		_fail("FoldParishRaidCollectingNodeForTest(intel-cipher-clue) failed")
		return
	await process_frame

	var unlocked_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(unlocked_graph.get("vhf_lure_available", false)):
		_fail("Expected vhf_lure_available == true after collecting intel-cipher-clue: " + str(unlocked_graph))
		return

	var cipher_selected: Dictionary = _hideout.call("SelectCorkboardCardForTest", "intel-cipher-clue") as Dictionary
	if String(cipher_selected.get("intel_note_text", "")).find("PREPARED") == -1:
		_fail("Expected intel-cipher-clue pin status PREPARED after fold, got: " + str(cipher_selected))
		return

	var unlocked_ui: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if bool(unlocked_ui.get("vhf_button_disabled", true)):
		_fail("Expected ArmVhfLureButton enabled after unlocking radio intel: " + str(unlocked_ui))
		return
	if String(unlocked_ui.get("vhf_button_text", "")) != "ARM VHF QRF LURE":
		_fail("Unexpected unlocked VHF button text: " + str(unlocked_ui))
		return

	var lure_btn: Button = _hideout.call("GetArmVhfLureButtonForTest") as Button
	if lure_btn == null:
		_fail("GetArmVhfLureButtonForTest returned null")
		return
	lure_btn.emit_signal("pressed")
	await process_frame

	var armed_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(armed_graph.get("vhf_lure_armed", false)):
		_fail("Expected vhf_lure_armed == true after pressing ArmVhfLureButton: " + str(armed_graph))
		return
	var armed_ui: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if not bool(armed_ui.get("vhf_button_pressed", false)):
		_fail("Expected vhf_button_pressed == true when armed: " + str(armed_ui))
		return
	if String(armed_ui.get("vhf_button_text", "")) != "VHF QRF LURE: ARMED (NEXT SORTIE)":
		_fail("Unexpected armed VHF button text: " + str(armed_ui))
		return

	# 5. AC-4: Folding a sortie consumes the armed VHF lure and refreshes the corkboard; advancing day ticks clock
	if not bool(session.call("FoldParishRaidCollectingNodeForTest", "")):
		_fail("FoldParishRaidCollectingNodeForTest('') failed")
		return
	await process_frame

	var consumed_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(consumed_graph.get("vhf_lure_consumed", false)):
		_fail("Expected vhf_lure_consumed == true after sortie fold: " + str(consumed_graph))
		return
	if bool(consumed_graph.get("vhf_lure_armed", true)):
		_fail("Expected vhf_lure_armed == false after sortie fold: " + str(consumed_graph))
		return

	var consumed_ui: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if not bool(consumed_ui.get("vhf_button_disabled", false)):
		_fail("Expected ArmVhfLureButton disabled when expended: " + str(consumed_ui))
		return
	if String(consumed_ui.get("vhf_button_text", "")) != "VHF QRF LURE: EXPENDED":
		_fail("Unexpected expended VHF button text: " + str(consumed_ui))
		return

	var rest_btn: Button = _hideout.get_node_or_null("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RestDayButton") as Button
	if rest_btn == null:
		_fail("Missing RestDayButton in HideoutScreen")
		return
	rest_btn.emit_signal("pressed")
	await process_frame

	var next_night_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if int(next_night_graph.get("nights_elapsed", 0)) < 1:
		_fail("Expected nights_elapsed >= 1 after RestDayButton, got: " + str(next_night_graph))
		return
	var next_night_ui: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	var post_countdown: String = String(next_night_ui.get("countdown_summary", ""))
	if post_countdown == countdown or post_countdown.find("NIGHTS LEFT: 6/7") == -1:
		_fail("Expected countdown_summary to refresh to NIGHTS LEFT: 6/7, got: " + post_countdown)
		return

	print("PARISH_CORKBOARD_UI_OK")
	quit(0)
"""

    File.WriteAllText(scriptPath, gdScript)
    try
        let psi = ProcessStartInfo(godotBin)
        psi.Arguments <- $"--headless --path \"{gameDir}\" --script \"{scriptPath}\""
        psi.RedirectStandardOutput <- true
        psi.RedirectStandardError <- true
        psi.UseShellExecute <- false
        psi.Environment.["HOME"] <- "/tmp/godot_home"
        Directory.CreateDirectory("/tmp/godot_home") |> ignore

        use proc = Process.Start(psi)
        let outTask = proc.StandardOutput.ReadToEndAsync()
        let errTask = proc.StandardError.ReadToEndAsync()
        let exited = proc.WaitForExit(60_000)
        if not exited then
            try proc.Kill(true) with _ -> ()
        let stdout = outTask.GetAwaiter().GetResult()
        let stderr = errTask.GetAwaiter().GetResult()
        Assert.True(exited, $"Godot headless verification timed out.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
        Assert.True(
            proc.ExitCode = 0 && stdout.Contains("PARISH_CORKBOARD_UI_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)
