module StayBehind.Core.Tests.ParishFinaleEndToEndTests

open System
open System.Diagnostics
open System.IO
open System.Text.RegularExpressions
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private assertAllNonButtonControlsIgnoreMouse (tscnPath: string) =
    let text = File.ReadAllText(tscnPath)
    let blocks = Regex.Split(text, @"(?=\[node )")
    let mutable controlCount = 0
    for block in blocks do
        let m = Regex.Match(block, @"^\[node name=""([^""]+)"" type=""([^""]+)""")
        if m.Success then
            let nodeName = m.Groups.[1].Value
            let nodeType = m.Groups.[2].Value
            if nodeType <> "CanvasLayer" && nodeType <> "SubViewport" && nodeType <> "Camera3D" then
                controlCount <- controlCount + 1
                let mf = Regex.Match(block, @"mouse_filter = (\d+)")
                Assert.True(mf.Success, $"Expected explicit mouse_filter on {Path.GetFileName(tscnPath)} node {nodeName} ({nodeType})")
                if nodeType = "Button" || nodeType = "CheckBox" then
                    Assert.Equal("0", mf.Groups.[1].Value)
                else
                    Assert.Equal("2", mf.Groups.[1].Value)
    Assert.True(controlCount > 10, $"Expected > 10 Control nodes in {Path.GetFileName(tscnPath)}")

[<Fact>]
let ``Hideout_and_Hud_scenes_bind_parish_banners_preserve_mouse_filter_zero_BoxMesh_and_enforce_600_line_cap`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let hideoutTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn")
    let hudTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn")
    let bindingsPath = Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenController.Bindings.cs")

    for path in [ hideoutTscnPath; hudTscnPath; bindingsPath ] do
        Assert.True(File.Exists(path), $"Expected file at {path}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(path))

    assertAllNonButtonControlsIgnoreMouse hideoutTscnPath
    assertAllNonButtonControlsIgnoreMouse hudTscnPath

    let hideoutTscn = File.ReadAllText(hideoutTscnPath)
    for requiredNode in
        [ "OperationVictoryBanner"
          "OperationVictoryLabel"
          "OperationFailedBanner"
          "OperationFailedLabel"
          "BugOutBanner"
          "BugOutBannerLabel"
          "RelocateHideoutButton"
          "DemolitionStatusLabel"
          "SitePressureLabel"
          "SignaturePreviewLabel" ] do
        Assert.Contains(requiredNode, hideoutTscn)

    let bindingsText = File.ReadAllText(bindingsPath)
    for requiredBinding in
        [ "_operationVictoryBanner"
          "_operationVictoryLabel"
          "vm.VictoryBannerText"
          "_operationFailedBanner"
          "_operationFailedLabel"
          "vm.DefeatBannerText"
          "_relocateHideoutButton"
          "!vm.CanRelocate"
          "_demolitionStatusLabel"
          "_sitePressureLabel"
          "_signaturePreviewLabel" ] do
        Assert.Contains(requiredBinding, bindingsText)

    for csFile in Directory.GetFiles(Path.Combine(gameDir, "Scripts", "Presentation"), "HideoutScreenController*.cs") do
        let text = File.ReadAllText(csFile)
        Assert.DoesNotContain("ChangeSceneToFile", text)
        Assert.DoesNotContain("FarmsteadScenePath", text)
        Assert.DoesNotContain("RoadsideRelayScenePath", text)
        Assert.DoesNotContain("res://Scenes/", text)
        Assert.DoesNotContain("BoxMesh", text)

    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories) do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 600, $"Expected {Path.GetFileName(fsFile)} < 600 lines, found {lines.Length}")
        let text = File.ReadAllText(fsFile)
        Assert.DoesNotContain("GodotSharp", text, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("open Godot", text, StringComparison.OrdinalIgnoreCase)

    for csFile in Directory.GetFiles(Path.Combine(gameDir, "Scripts"), "*.cs", SearchOption.AllDirectories) do
        let lines = File.ReadAllLines(csFile)
        Assert.True(lines.Length < 600, $"Expected {Path.GetFileName(csFile)} < 600 lines, found {lines.Length}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(csFile))

[<Fact>]
let ``Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_parish_finale_e2e_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

func _fail(msg: String) -> void:
	printerr("PARISH_FINALE_E2E_FAIL: " + msg)
	quit(1)

func _wait_nav_advance(nav_map: RID, pre_iter: int) -> bool:
	var cur_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var wait_frames: int = 0
	while cur_iter <= pre_iter and wait_frames < 120:
		await physics_frame
		cur_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		wait_frames += 1
	return cur_iter > pre_iter

func _stage_all_soldiers_at(sim_host: Node, pos: Vector3) -> void:
	for sid: String in ["soldier-1", "soldier-2", "soldier-3", "soldier-4"]:
		if int(sim_host.call("GetSoldierHp", sid)) > 0:
			sim_host.call("StageOperatorForCombatTest", sid, pos)

func _initialize() -> void:
	call_deferred("_run_checks")

func _run_checks() -> void:
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	var hideout_packed: PackedScene = ResourceLoader.load("res://Scenes/Ui/HideoutScreen.tscn") as PackedScene
	var raid_packed: PackedScene = ResourceLoader.load("res://Scenes/Maps/RaidHost.tscn") as PackedScene
	if hideout_packed == null or raid_packed == null:
		_fail("Failed to load HideoutScreen.tscn or RaidHost.tscn")
		return

	var nav_map: RID = get_root().get_world_3d().get_navigation_map()

	# =========================================================================
	# AC-2 Step 1: Day 1 HideoutScreen boots in Parish mode (DAY 1 / 7, 28 troops)
	# =========================================================================
	if not bool(session.call("StartParishOperationForTest", 23)):
		_fail("StartParishOperationForTest(23) failed")
		return

	var hideout1: Control = hideout_packed.instantiate() as Control
	get_root().add_child(hideout1)
	await process_frame

	var day_lbl1: Label = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/DayHeaderLabel") as Label
	var demo_lbl1: Label = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/DemolitionStatusLabel") as Label
	var press_lbl1: Label = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/SitePressureLabel") as Label
	var reloc_btn1: Button = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RelocateHideoutButton") as Button
	var vic_banner1: Control = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner") as Control
	var fail_banner1: Control = hideout1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner") as Control

	if day_lbl1.text != "DAY 1 / 7":
		_fail("Expected Day 1 header 'DAY 1 / 7', got '" + day_lbl1.text + "'")
		return
	if not reloc_btn1.disabled:
		_fail("Expected RelocateHideoutButton disabled in parish mode")
		return
	if not demo_lbl1.text.contains("GARRISON: 28 TROOPS") or not demo_lbl1.text.contains("[COMMS: INTACT | FUEL: INTACT | HQ: INTACT]"):
		_fail("Unexpected Day 1 DemolitionStatusLabel: '" + demo_lbl1.text + "'")
		return
	if not press_lbl1.text.contains("QRF: ~25s"):
		_fail("Expected Day 1 SitePressureLabel to include 'QRF: ~25s', got '" + press_lbl1.text + "'")
		return
	if vic_banner1.visible or fail_banner1.visible:
		_fail("Expected terminal banners hidden on Day 1")
		return

	var graph1: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if bool(graph1.get("is_headworks_vulnerable", true)) or int(graph1.get("nights_remaining", -1)) != 7:
		_fail("Expected Day 1 sealed Headworks and 7 nights remaining, got " + str(graph1))
		return

	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Day 1")
		return
	hideout1.queue_free()
	await process_frame

	# =========================================================================
	# AC-2 Step 2: Day 1 RaidHost — Verify Night 1 Headworks gate blocks PE8, then sabotage relay + fuel (+ leverage if needed), extract
	# =========================================================================
	var pre_iter1: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid1: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid1)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter1):
		_fail("Day 1 navmesh did not bake")
		return

	var sim1: Node = raid1.get_node("SimulationHost")
	var hud1: Node = raid1.get_node("TacticalHud")
	var asm1: Node = raid1.get_node("ParishSceneAssembler")
	var sum1: Dictionary = asm1.call("GetAssembledSummaryForTest") as Dictionary
	var base_spawn: Vector3 = sum1.get("base_spawn", Vector3.ZERO) as Vector3
	var farm_approach: Vector3 = sum1.get("farmstead_approach", Vector3.ZERO) as Vector3
	var farm_origin: Vector3 = sum1.get("farmstead_origin", Vector3.ZERO) as Vector3
	var garrison_qrf: Vector3 = sum1.get("garrison_qrf_anchor", Vector3.ZERO) as Vector3

	sim1.call("FinishHatchAndStepForTest", 0.05)
	if bool(sim1.get("IsHeadworksVulnerable")):
		_fail("Expected Night 1 SimulationHost.IsHeadworksVulnerable == false")
		return
	if String(hud1.get("RelayObjectiveText")) != "HEADWORKS SEALED — OPEN A VECTOR":
		_fail("Expected Day 1 HUD RelayObjectiveText 'HEADWORKS SEALED — OPEN A VECTOR', got '" + String(hud1.get("RelayObjectiveText")) + "'")
		return

	var hq_pos1: Vector3 = sim1.call("GetTacticalFixturePosition", "russian_garrison_poi:garrison-hq-dump") as Vector3
	if hq_pos1.is_equal_approx(Vector3.ZERO):
		_fail("Missing russian_garrison_poi:garrison-hq-dump position on Day 1")
		return
	sim1.call("StageOperatorForCombatTest", "soldier-3", hq_pos1 + Vector3(0.0, 0.0, 1.5))
	sim1.call("EnqueueUseKitItemAtForTest", "soldier-3", "pe8", hq_pos1)
	sim1.call("FinishHatchAndStepForTest", 0.1)
	if not bool(hud1.get("IsHeadworksGateBlockedNoticeVisible")) or not String(hud1.get("HeadworksGateBlockedText")).contains("HEADWORKS SEALED"):
		_fail("Expected TacticalHud HeadworksGateBlocked notice on Night 1 sealed PE8 attempt, visible=" + str(hud1.get("IsHeadworksGateBlockedNoticeVisible")) + " text='" + String(hud1.get("HeadworksGateBlockedText")) + "'")
		return

	var mast_pos: Vector3 = sim1.call("GetTacticalFixturePosition", "roadside_relay_poi:relay-mast-pe8") as Vector3
	if mast_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing roadside_relay_poi:relay-mast-pe8 position")
		return
	sim1.call("StageOperatorForCombatTest", "soldier-3", mast_pos + Vector3(0.0, 0.0, 1.5))
	sim1.call("EnqueueUseKitItemAtForTest", "soldier-3", "pe8", mast_pos)
	sim1.call("FinishHatchAndStepForTest", 0.5)

	var fuel_pos: Vector3 = sim1.call("GetTacticalFixturePosition", "russian_garrison_poi:garrison-fuel-depot") as Vector3
	if fuel_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing russian_garrison_poi:garrison-fuel-depot position")
		return
	sim1.call("StageOperatorForCombatTest", "soldier-3", fuel_pos + Vector3(0.0, 0.0, 1.5))
	sim1.call("EnqueueUseKitItemAtForTest", "soldier-3", "thermite", fuel_pos)
	sim1.call("FinishHatchAndStepForTest", 9.0)

	# If this seed bound sys-heavy-fuel to farm-vehicle instead of garrison-fuel-depot, also collect PhysicalAccess containers to open vec-covert-cipher cleanly.
	if String(graph1.get("heavy_fuel_world_id", "")) != "russian_garrison_poi:garrison-fuel-depot":
		var access_ids: Array = graph1.get("access_world_ids", []) as Array
		for aid_var in access_ids:
			var aid: String = String(aid_var)
			var lpos: Vector3 = sim1.call("GetLootNodePosition", aid) as Vector3
			if not lpos.is_equal_approx(Vector3.ZERO):
				sim1.call("StageOperatorForCombatTest", "soldier-1", lpos + Vector3(0.0, 0.0, 1.0))
				sim1.call("EnqueueInteractCommand", "soldier-1", aid)
				sim1.call("FinishHatchAndStepForTest", 4.0)

	_stage_all_soldiers_at(sim1, base_spawn)
	sim1.call("EnqueueExtractAllForTest")
	sim1.call("FinishHatchAndStepForTest", 0.5)
	if int(sim1.get("MissionOutcome")) != 1:
		_fail("Expected Day 1 extraction Victory (1), got " + str(sim1.get("MissionOutcome")))
		return
	if not bool(sim1.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Day 1")
		return

	var graph_after_day1: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(graph_after_day1.get("is_headworks_vulnerable", false)):
		_fail("Expected IsHeadworksVulnerable == true after Day 1 vector opening, got " + str(graph_after_day1))
		return

	raid1.queue_free()
	await process_frame
	await process_frame

	# =========================================================================
	# AC-2 Step 3: Day 2 HideoutScreen displays QRF: ~60s + CUT/BURNED tags; re-arm PE8
	# =========================================================================
	var hideout2: Control = hideout_packed.instantiate() as Control
	get_root().add_child(hideout2)
	await process_frame

	var day_lbl2: Label = hideout2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/HeaderRow/DayHeaderLabel") as Label
	var demo_lbl2: Label = hideout2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/StockpilePanel/MarginContainer/StockpileStack/DemolitionStatusLabel") as Label
	var press_lbl2: Label = hideout2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/ThreatPanel/MarginContainer/ThreatStack/SitePressureLabel") as Label
	var ord_btn2: Button = hideout2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/RosterPanel/MarginContainer/RosterList/RosterSlot2/OrdnanceButton2") as Button

	if day_lbl2.text != "DAY 1 / 7":
		_fail("Expected same-night Day 1 header 'DAY 1 / 7', got '" + day_lbl2.text + "'")
		return
	if not press_lbl2.text.contains("QRF: ~60s"):
		_fail("Expected Day 2 SitePressureLabel to display 'QRF: ~60s', got '" + press_lbl2.text + "'")
		return
	if not demo_lbl2.text.contains("[COMMS: CUT | FUEL: BURNED | HQ: INTACT]"):
		_fail("Expected Day 2 DemolitionStatusLabel to display cut comms & burned fuel, got '" + demo_lbl2.text + "'")
		return

	# Equip Armoury's spare PE8 onto soldier-3 for HQ sabotage on Day 2
	var cyc: int = 0
	while not ord_btn2.text.contains("PE8") and cyc < 6:
		ord_btn2.emit_signal("pressed")
		await process_frame
		cyc += 1
	if not ord_btn2.text.contains("PE8"):
		_fail("Failed to equip PE8 on soldier-3 via OrdnanceButton2, text='" + ord_btn2.text + "'")
		return

	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Day 2")
		return
	hideout2.queue_free()
	await process_frame

	# =========================================================================
	# AC-2 Step 4 & AC-3: Day 2 RaidHost — 60s countdown + 4-man slowed QRF + HQ PE8 + 0-troop HUD + Victory
	# =========================================================================
	var pre_iter2: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid2: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid2)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter2):
		_fail("Day 2 navmesh did not bake")
		return

	var sim2: Node = raid2.get_node("SimulationHost")
	var hud2: Node = raid2.get_node("TacticalHud")
	sim2.call("FinishHatchAndStepForTest", 0.05)
	if not bool(sim2.get("IsHeadworksVulnerable")):
		_fail("Expected Day 2 SimulationHost.IsHeadworksVulnerable == true")
		return
	if String(hud2.get("RelayObjectiveText")) != "HEADWORKS VULNERABLE — PLANT CHARGE":
		_fail("Expected Day 2 HUD RelayObjectiveText 'HEADWORKS VULNERABLE — PLANT CHARGE', got '" + String(hud2.get("RelayObjectiveText")) + "'")
		return

	var contact_pos: Vector3 = farm_approach.move_toward(farm_origin, 10.0)
	sim2.call("StageOperatorForCombatTest", "soldier-1", farm_approach)
	sim2.call("EnqueueThrowGrenadeCommand", "soldier-1", contact_pos)
	sim2.call("FinishHatchAndStepForTest", 2.0)

	if not bool(sim2.get("HasQrfTimer")):
		_fail("Expected QRF timer on Day 2 loud contact")
		return
	var qrf_rem2: float = float(sim2.get("QrfRemainingSeconds"))
	if qrf_rem2 < 56.0 or qrf_rem2 > 60.5:
		_fail("Expected ~60s Comms-sabotaged QRF countdown on Day 2, got " + str(qrf_rem2))
		return

	sim2.call("FinishHatchAndStepForTest", 60.0)
	await physics_frame

	var qrf_positions: Dictionary = {}
	for i: int in range(1, 5):
		var qid: String = "patrol-qrf-w1-" + str(i)
		if int(sim2.call("GetPatrolHp", qid)) <= 0:
			_fail("Expected living 4-man QRF trooper " + qid)
			return
		var qpos: Vector3 = sim2.call("GetPatrolPosition", qid) as Vector3
		var gate_dist: float = Vector2(qpos.x, qpos.z).distance_to(Vector2(garrison_qrf.x, garrison_qrf.z))
		if gate_dist > 6.5:
			_fail("QRF trooper " + qid + " spawned too far from GarrisonQrfAnchor: " + str(gate_dist))
			return
		qrf_positions[qid] = qpos

	if int(sim2.call("GetPatrolHp", "patrol-qrf-w1-5")) > 0:
		_fail("Expected Fuel-sabotaged parish QRF wave to cap at 4 troopers, found patrol-qrf-w1-5 alive")
		return

	sim2.call("FinishHatchAndStepForTest", 4.0)
	await physics_frame
	for i: int in range(1, 5):
		var qid: String = "patrol-qrf-w1-" + str(i)
		var start_p: Vector3 = qrf_positions[qid] as Vector3
		var after_p: Vector3 = sim2.call("GetPatrolPosition", qid) as Vector3
		var dist_moved: float = Vector2(start_p.x, start_p.z).distance_to(Vector2(after_p.x, after_p.z))
		if dist_moved < 10.0 or dist_moved > 14.0:
			_fail("Expected Fuel-slowed QRF trooper " + qid + " displacement in [10.0..14.0]m over 4s, got " + str(dist_moved))
			return

	# AC-3: Rig vulnerable russian_garrison_poi:garrison-hq-dump with DelayPe8, detonate -> HUD prompt -> extract -> Headworks victory
	var hq_pos: Vector3 = sim2.call("GetTacticalFixturePosition", "russian_garrison_poi:garrison-hq-dump") as Vector3
	if hq_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing russian_garrison_poi:garrison-hq-dump position")
		return
	sim2.call("StageOperatorForCombatTest", "soldier-3", hq_pos + Vector3(0.0, 0.0, 1.5))
	sim2.call("EnqueueUseKitItemAtForTest", "soldier-3", "pe8", hq_pos)
	sim2.call("FinishHatchAndStepForTest", 0.5)
	await process_frame
	if not String(hud2.get("RelayObjectiveText")).begins_with("HEADWORKS: PE8 ARMED"):
		_fail("Expected armed Headworks PE8 HUD prompt, got '" + String(hud2.get("RelayObjectiveText")) + "'")
		return

	sim2.call("EliminateRemainingEnemyForceForTest")
	sim2.call("FinishHatchAndStepForTest", 60.5)
	await process_frame

	var relay_obj_text: String = String(hud2.get("RelayObjectiveText"))
	var bergen_text: String = String(hud2.get("BergenStatusText"))
	if relay_obj_text != "HEADWORKS DESTROYED — EXTRACT!":
		_fail("Expected TacticalHud RelayObjectiveText 'HEADWORKS DESTROYED — EXTRACT!', got '" + relay_obj_text + "'")
		return
	if bergen_text != "HEADWORKS DESTROYED — EXTRACT!":
		_fail("Expected TacticalHud BergenStatusText 'HEADWORKS DESTROYED — EXTRACT!', got '" + bergen_text + "'")
		return

	_stage_all_soldiers_at(sim2, base_spawn)
	sim2.call("EnqueueExtractAllForTest")
	sim2.call("FinishHatchAndStepForTest", 0.5)
	if int(sim2.get("MissionOutcome")) != 1:
		_fail("Expected Day 2 extraction Victory (1), got " + str(sim2.get("MissionOutcome")))
		return
	if not bool(sim2.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Day 2")
		return

	raid2.queue_free()
	await process_frame
	await process_frame

	if bool(session.get("IsOperationActive")):
		_fail("Expected OperationSession.IsOperationActive == false after Headworks destruction victory")
		return
	var vic_state: Dictionary = session.call("GetParishStateForTest") as Dictionary
	var vic_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(vic_state.get("is_hq_sabotaged", false)) or not bool(vic_graph.get("is_headworks_destroyed", false)):
		_fail("Expected is_hq_sabotaged == true and is_headworks_destroyed == true, got state=" + str(vic_state) + " graph=" + str(vic_graph))
		return

	var hideout3: Control = hideout_packed.instantiate() as Control
	get_root().add_child(hideout3)
	await process_frame

	var vic_banner3: Control = hideout3.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner") as Control
	var vic_lbl3: Label = hideout3.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationVictoryBanner/MarginContainer/BannerStack/OperationVictoryLabel") as Label
	if not vic_banner3.visible or vic_lbl3.text != "SECTOR SECURED — BUNKER HEADWORKS DESTROYED":
		_fail("Expected VictoryBanner visible with 'SECTOR SECURED — BUNKER HEADWORKS DESTROYED', visible=" + str(vic_banner3.visible) + " text='" + vic_lbl3.text + "'")
		return

	hideout3.queue_free()
	await process_frame

	# =========================================================================
	# AC-4a: 90% compromise + Cook/Radio preview -> OB DESTROYED — ALL KIA! -> Overnight Defeat
	# =========================================================================
	session.call("StartParishOperationForTest", 77)
	session.call("SetHideoutCompromiseForTest", 90)

	var hideout_ob1: Control = hideout_packed.instantiate() as Control
	get_root().add_child(hideout_ob1)
	await process_frame

	var cook_toggle: CheckBox = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/TaskToggleRow/CookHotMealToggle") as CheckBox
	var radio_tx_btn: Button = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/RadioRow/RadioTransmitButton") as Button
	var sig_lbl: Label = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/DayPlanPanel/MarginContainer/DayPlanStack/SignaturePreviewLabel") as Label
	var commit_btn: Button = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/CommitDayButton") as Button
	var fail_banner_ob1: Control = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner") as Control
	var fail_lbl_ob1: Label = hideout_ob1.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/OperationFailedLabel") as Label

	cook_toggle.button_pressed = true
	radio_tx_btn.emit_signal("pressed")
	await process_frame
	if not sig_lbl.text.contains("OB DESTROYED — ALL KIA!"):
		_fail("Expected SignaturePreviewLabel to display 'OB DESTROYED — ALL KIA!', got '" + sig_lbl.text + "'")
		return

	commit_btn.emit_signal("pressed")
	await process_frame
	if not fail_banner_ob1.visible or fail_lbl_ob1.text != "OB DESTROYED — ALL HANDS LOST":
		_fail("Expected overnight OB banner 'OB DESTROYED — ALL HANDS LOST', visible=" + str(fail_banner_ob1.visible) + " text='" + fail_lbl_ob1.text + "'")
		return

	var ob1_state: Dictionary = session.call("GetParishStateForTest") as Dictionary
	if int(ob1_state.get("living_soldiers", -1)) != 0 or not bool(ob1_state.get("is_ob_destroyed", false)):
		_fail("Expected 0 living soldiers and is_ob_destroyed == true after overnight OB destruction, got " + str(ob1_state))
		return

	hideout_ob1.queue_free()
	await process_frame

	# =========================================================================
	# AC-4b: 90% compromise + hot-spotted extraction -> SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)
	# =========================================================================
	session.call("StartParishOperationForTest", 88)
	session.call("SetHideoutCompromiseForTest", 90)
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed for hot-extraction OB test")
		return

	var pre_iter_ob: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid_ob: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid_ob)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter_ob):
		_fail("Hot-extraction OB navmesh did not bake")
		return

	var sim_ob: Node = raid_ob.get_node("SimulationHost")
	var asm_ob: Node = raid_ob.get_node("ParishSceneAssembler")
	var sum_ob: Dictionary = asm_ob.call("GetAssembledSummaryForTest") as Dictionary
	var ob_spawn: Vector3 = sum_ob.get("base_spawn", Vector3.ZERO) as Vector3
	sim_ob.call("FinishHatchAndStepForTest", 0.05)

	# Stage a living enemy within 8m of woodland OB so extraction triggers hot proximity/LOS exposure (+25..60%)
	sim_ob.call("StagePatrolMemberForTest", "farmstead_poi:patrol-1", ob_spawn + Vector3(0.0, 0.0, -8.0))
	_stage_all_soldiers_at(sim_ob, ob_spawn)
	sim_ob.call("EnqueueExtractAllForTest")
	sim_ob.call("FinishHatchAndStepForTest", 0.5)
	if int(sim_ob.get("MissionOutcome")) != 1:
		_fail("Expected hot-extraction MissionOutcome == 1, got " + str(sim_ob.get("MissionOutcome")))
		return
	if not bool(sim_ob.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on hot-extraction OB test")
		return

	raid_ob.queue_free()
	await process_frame
	await process_frame

	var ob2_state: Dictionary = session.call("GetParishStateForTest") as Dictionary
	if int(ob2_state.get("living_soldiers", 0)) != 4 or int(ob2_state.get("total_stockpiles", -1)) != 0 or int(ob2_state.get("armoury_charges", -1)) != 0:
		_fail("Expected 4 living soldiers and zeroed stockpiles on hot-extraction OB destruction, got " + str(ob2_state))
		return

	var hideout_ob2: Control = hideout_packed.instantiate() as Control
	get_root().add_child(hideout_ob2)
	await process_frame

	var fail_banner_ob2: Control = hideout_ob2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner") as Control
	var fail_lbl_ob2: Label = hideout_ob2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/OperationFailedBanner/MarginContainer/BannerStack/OperationFailedLabel") as Label
	var roster_row0: Label = hideout_ob2.get_node("CenterContainer/HideoutPanel/MarginContainer/MainStack/RosterPanel/MarginContainer/RosterList/RosterSlot0/RosterRow0") as Label
	if not fail_banner_ob2.visible or fail_lbl_ob2.text != "SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)":
		_fail("Expected hot-extraction OB banner 'SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)', visible=" + str(fail_banner_ob2.visible) + " text='" + fail_lbl_ob2.text + "'")
		return
	if not roster_row0.visible or roster_row0.text.contains("KIA"):
		_fail("Expected surviving roster row intact, got '" + roster_row0.text + "'")
		return

	hideout_ob2.queue_free()
	await process_frame
	print("PARISH_FINALE_E2E_OK")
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
        let exited = proc.WaitForExit(90_000)
        if not exited then
            try proc.Kill(true) with _ -> ()
        let stdout = outTask.GetAwaiter().GetResult()
        let stderr = errTask.GetAwaiter().GetResult()
        Assert.True(exited, $"Godot headless verification timed out.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
        Assert.True(
            proc.ExitCode = 0 && stdout.Contains("PARISH_FINALE_E2E_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)
