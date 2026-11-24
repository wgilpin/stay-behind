extends SceneTree

var _hideout: Control = null

func _fail(msg: String) -> void:
	printerr("PHASE04_CAMPAIGN_E2E_FAIL: " + msg)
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
	var offsets: Array[Vector3] = [
		Vector3(0.0, 0.0, 0.0),
		Vector3(1.2, 0.0, 0.0),
		Vector3(-1.2, 0.0, 0.0),
		Vector3(0.0, 0.0, 1.2)
	]
	for idx: int in range(4):
		var sid: String = "soldier-" + str(idx + 1)
		sim_host.call("StageOperatorForCombatTest", sid, pos + offsets[idx])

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

func _count_poi_prep(entries: Array, poi_id: String) -> int:
	var count: int = 0
	for item: Variant in entries:
		var dict_item: Dictionary = item as Dictionary
		if String(dict_item.get("poi_instance_id", "")) == poi_id:
			count += 1
	return count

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
		"StartParishOperationForTest",
		"QueueParishRaidForTest",
		"GetSabotageGraphStateForTest",
		"GetParishStateForTest",
		"GetDormantPrepEntriesForTest",
		"EquipArmouryPe8ForTest"
	]:
		if not session.has_method(req_session_method):
			_fail("OperationSession missing helper method: " + req_session_method)
			return

	for req_hideout_method: String in [
		"GetCorkboardUiSummaryForTest",
		"SelectCorkboardCardForTest"
	]:
		if not _hideout.has_method(req_hideout_method):
			_fail("HideoutScreenController missing helper method: " + req_hideout_method)
			return

	var rest_btn: Button = _hideout.get_node_or_null("CenterContainer/HideoutPanel/MarginContainer/MainStack/ActionBar/RestDayButton") as Button
	if rest_btn == null:
		_fail("Missing RestDayButton in HideoutScreen")
		return

	if not _assert_no_box_mesh_recursive(_hideout, "HideoutScreen"):
		return

	await process_frame

	if not bool(session.call("StartParishOperationForTest", 101)):
		_fail("StartParishOperationForTest(101) returned false")
		return
	await process_frame

	var raid_packed: PackedScene = ResourceLoader.load("res://Scenes/Maps/RaidHost.tscn") as PackedScene
	if raid_packed == null:
		_fail("Failed to load res://Scenes/Maps/RaidHost.tscn")
		return

	var nav_map: RID = get_root().get_world_3d().get_navigation_map()

	# -------------------------------------------------------------------------
	# Step 1 & 2 (AC-4): Night 1 Headworks blocked, clean quiet breach + dormant charges
	# -------------------------------------------------------------------------
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Night 1")
		return

	var pre_iter0: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid0: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid0)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter0):
		_fail("Night 1 navmesh did not bake")
		return

	var sim0: Node = raid0.get_node_or_null("SimulationHost")
	var asm0: Node = raid0.get_node_or_null("ParishSceneAssembler")
	if sim0 == null or asm0 == null:
		_fail("Night 1 RaidHost missing SimulationHost or ParishSceneAssembler")
		return

	if bool(sim0.get("IsHeadworksVulnerable")):
		_fail("Expected Night 1 IsHeadworksVulnerable == false")
		return

	var sum0: Dictionary = asm0.call("GetAssembledSummaryForTest") as Dictionary
	var base_spawn: Vector3 = sum0.get("base_spawn", Vector3.ZERO) as Vector3
	var farm_origin: Vector3 = sum0.get("farmstead_origin", Vector3.ZERO) as Vector3

	var hw_id: String = "russian_garrison_poi:garrison-hq-dump"
	var hw_pos: Vector3 = sim0.call("GetTacticalFixturePosition", hw_id) as Vector3
	var wire_id: String = "farmstead_poi:breach-farm-wire"
	var wire_pos: Vector3 = sim0.call("GetTacticalFixturePosition", wire_id) as Vector3
	var farm_veh_id: String = "farmstead_poi:farm-vehicle"
	var farm_veh_pos: Vector3 = sim0.call("GetTacticalFixturePosition", farm_veh_id) as Vector3
	var relay_mast_id: String = "roadside_relay_poi:relay-mast-pe8"
	var relay_mast_pos: Vector3 = sim0.call("GetTacticalFixturePosition", relay_mast_id) as Vector3

	if hw_pos.is_equal_approx(Vector3.ZERO) or wire_pos.is_equal_approx(Vector3.ZERO) or farm_veh_pos.is_equal_approx(Vector3.ZERO) or relay_mast_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing tactical fixture position on Night 1")
		return

	sim0.call("FinishHatchAndStepForTest", 0.05)

	# Attempt PE8 on locked Night 1 Headworks -> must refuse without consuming soldier-3's charge
	sim0.call("StageOperatorForCombatTest", "soldier-3", hw_pos + Vector3(0.0, 0.0, 1.2))
	sim0.call("EnqueueUseKitItemAtForTest", "soldier-3", "pe8", hw_pos)
	sim0.call("FinishHatchAndStepForTest", 0.25)

	var graph_blocked: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if bool(graph_blocked.get("is_headworks_vulnerable", true)) or bool(graph_blocked.get("is_headworks_destroyed", true)):
		_fail("Expected Night 1 Headworks to remain locked and intact: " + str(graph_blocked))
		return

	# Quietly breach farmstead wire (soldier-1 has BoltCutters)
	sim0.call("StageOperatorForBreachTest", "soldier-1", wire_pos + Vector3(0.0, 0.0, 0.8))
	sim0.call("EnqueueInteractCommand", "soldier-1", wire_id)
	sim0.call("FinishHatchAndStepForTest", 3.0)
	if not bool(sim0.call("IsTacticalFixtureOpen", wire_id)):
		_fail("Expected farmstead_poi:breach-farm-wire to open quietly on Night 1")
		return

	# Stage dormant_thermite on farm-vehicle and dormant_pe8 on roadside_relay_poi:relay-mast-pe8
	# (proves Night 1 Headworks gate preserved soldier-3's PE8 charge, and keeps roadside_relay_poi as unalerted control!)
	sim0.call("StageOperatorForBreachTest", "soldier-3", farm_veh_pos + Vector3(0.0, 0.0, 1.2))
	sim0.call("EnqueueUseKitItemAtForTest", "soldier-3", "dormant_thermite", farm_veh_pos)
	sim0.call("FinishHatchAndStepForTest", 0.2)

	sim0.call("StageOperatorForBreachTest", "soldier-3", relay_mast_pos + Vector3(0.0, 0.0, 1.2))
	sim0.call("EnqueueUseKitItemAtForTest", "soldier-3", "dormant_pe8", relay_mast_pos)
	sim0.call("FinishHatchAndStepForTest", 0.2)

	_stage_all_soldiers_at(sim0, base_spawn)
	sim0.call("EnqueueExtractAllForTest")
	sim0.call("FinishHatchAndStepForTest", 0.5)
	if int(sim0.get("MissionOutcome")) != 1:
		_fail("Expected Night 1 clean extraction Victory (1), got " + str(sim0.get("MissionOutcome")))
		return
	if not bool(sim0.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Night 1")
		return

	raid0.queue_free()
	await process_frame
	await process_frame

	# Advance overnight via HideoutScreen RestDayButton -> Night 2
	rest_btn.emit_signal("pressed")
	await process_frame

	# -------------------------------------------------------------------------
	# Step 3 (AC-4): HideoutScreen OB Corkboard shows updated clock + dormant-prep badge
	# -------------------------------------------------------------------------
	var entries_after_clean: Array = session.call("GetDormantPrepEntriesForTest") as Array
	if _count_poi_prep(entries_after_clean, "farmstead_poi") != 2:
		_fail("Expected 2 dormant prep entries for farmstead_poi, got " + str(entries_after_clean))
		return
	if _count_poi_prep(entries_after_clean, "roadside_relay_poi") != 1:
		_fail("Expected 1 dormant prep entry for roadside_relay_poi, got " + str(entries_after_clean))
		return

	var ui_night2: Dictionary = _hideout.call("GetCorkboardUiSummaryForTest") as Dictionary
	if not bool(ui_night2.get("panel_visible", false)):
		_fail("Expected CorkboardPanel visible on Night 2: " + str(ui_night2))
		return
	var countdown2: String = String(ui_night2.get("countdown_summary", ""))
	if countdown2.find("NIGHTS LEFT: 6/7") == -1:
		_fail("Expected NIGHTS LEFT: 6/7 after Night 1 rest, got " + countdown2)
		return

	var farm_card_id: String = ""
	var all_cards: Array = ui_night2.get("all_card_ids", []) as Array
	for cid_var: Variant in all_cards:
		var cid: String = String(cid_var)
		var sel: Dictionary = _hideout.call("SelectCorkboardCardForTest", cid) as Dictionary
		var note: String = String(sel.get("intel_note_text", ""))
		if note.find("PREP 2") != -1:
			farm_card_id = cid
			break
	if farm_card_id == "":
		_fail("Expected at least one farmstead_poi corkboard card to surface PREP 2 badge in intel_note_text")
		return

	# -------------------------------------------------------------------------
	# Step 4 (AC-4): ParishSceneAssembler loads Night 2 with clean breach open + navmesh updated
	# -------------------------------------------------------------------------
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Night 2")
		return

	var pre_iter1: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid1: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid1)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter1):
		_fail("Night 2 navmesh did not bake")
		return

	var nav1: NavigationRegion3D = raid1.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var sim1: Node = raid1.get_node_or_null("SimulationHost")
	if nav1 == null or sim1 == null:
		_fail("Night 2 RaidHost missing NavigationRegion3D or SimulationHost")
		return

	var wire_obs1: StaticBody3D = nav1.get_node_or_null("farmstead_poi/FarmWireFenceObstacle") as StaticBody3D
	if wire_obs1 == null:
		_fail("Missing farmstead_poi/FarmWireFenceObstacle on Night 2")
		return
	var wire_col1: CollisionShape3D = wire_obs1.get_node_or_null("CollisionShape3D") as CollisionShape3D
	if wire_col1 == null:
		_fail("Missing CollisionShape3D under FarmWireFenceObstacle on Night 2")
		return
	if wire_obs1.visible or not wire_col1.disabled or not bool(wire_obs1.get_meta("breach_opened", false)):
		_fail("Expected clean Night 1 wire breach to stay open on Night 2 reload")
		return
	if not bool(sim1.call("IsTacticalFixtureOpen", wire_id)):
		_fail("Expected SimulationHost IsTacticalFixtureOpen == true for persisted wire breach")
		return

	var nav_from: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, wire_obs1.to_global(Vector3(-2.5, 0.0, 0.0)))
	var nav_to: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, wire_obs1.to_global(Vector3(2.5, 0.0, 0.0)))
	var open_path: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, nav_from, nav_to, true)
	if open_path.size() < 2 or open_path[open_path.size() - 1].distance_to(nav_to) > 1.0:
		_fail("Expected navmesh path through open wire breach on Night 2, got path size " + str(open_path.size()))
		return

	# -------------------------------------------------------------------------
	# Step 5 (AC-4): Alerted sortie at farmstead_poi sweeps its prep & relocks breach,
	# while unalerted roadside_relay_poi dormant prep survives
	# -------------------------------------------------------------------------
	sim1.call("FinishHatchAndStepForTest", 0.05)
	sim1.call("StagePatrolMemberForTest", "farmstead_poi:patrol-1", farm_origin)
	sim1.call("StageOperatorForCombatTest", "soldier-1", farm_origin + Vector3(0.0, 0.0, 7.0))
	sim1.call("EnqueueThrowGrenadeCommand", "soldier-1", farm_origin)
	sim1.call("FinishHatchAndStepForTest", 4.5)

	_stage_all_soldiers_at(sim1, base_spawn)
	sim1.call("EnqueueExtractAllForTest")
	sim1.call("FinishHatchAndStepForTest", 0.5)
	if int(sim1.get("MissionOutcome")) != 1:
		_fail("Expected Night 2 alerted extraction Victory (1), got " + str(sim1.get("MissionOutcome")))
		return
	if not bool(sim1.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Night 2")
		return

	raid1.queue_free()
	await process_frame
	await process_frame

	var entries_after_sweep: Array = session.call("GetDormantPrepEntriesForTest") as Array
	if _count_poi_prep(entries_after_sweep, "farmstead_poi") != 0:
		_fail("Expected farmstead_poi dormant prep swept after alert, got " + str(entries_after_sweep))
		return
	if _count_poi_prep(entries_after_sweep, "roadside_relay_poi") != 1:
		_fail("Expected unalerted roadside_relay_poi dormant prep to survive sweep, got " + str(entries_after_sweep))
		return

	var swept_card_ui: Dictionary = _hideout.call("SelectCorkboardCardForTest", farm_card_id) as Dictionary
	if String(swept_card_ui.get("intel_note_text", "")).find("PREP") != -1:
		_fail("Expected swept farmstead_poi card PREP badge cleared on corkboard, got " + str(swept_card_ui))
		return

	# Reload Night 3 -> verify farmstead breach is closed again; collect access nodes to unlock Headworks
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Night 3")
		return

	var pre_iter2: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid2: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid2)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter2):
		_fail("Night 3 navmesh did not bake")
		return

	var nav2: NavigationRegion3D = raid2.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var sim2: Node = raid2.get_node_or_null("SimulationHost")
	var wire_obs2: StaticBody3D = nav2.get_node_or_null("farmstead_poi/FarmWireFenceObstacle") as StaticBody3D
	if wire_obs2 == null:
		_fail("Missing farmstead_poi/FarmWireFenceObstacle on Night 3")
		return
	var wire_col2: CollisionShape3D = wire_obs2.get_node_or_null("CollisionShape3D") as CollisionShape3D
	if wire_col2 == null or not wire_obs2.visible or wire_col2.disabled or bool(wire_obs2.get_meta("breach_opened", false)):
		_fail("Expected swept farmstead wire breach to stay closed on Night 3 reload")
		return
	if bool(sim2.call("IsTacticalFixtureOpen", wire_id)):
		_fail("Expected IsTacticalFixtureOpen == false for swept wire breach on Night 3")
		return

	# -------------------------------------------------------------------------
	# Step 6 (AC-4): Unlock Headworks (access_world_ids) then destroy Bunker Headworks -> OperationVictory
	# -------------------------------------------------------------------------
	var graph2: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	var access_ids: Array = graph2.get("access_world_ids", []) as Array
	if access_ids.size() < 2:
		_fail("Expected 2 access_world_ids in GetSabotageGraphStateForTest, got " + str(access_ids))
		return

	sim2.call("FinishHatchAndStepForTest", 0.05)
	var access0_id: String = String(access_ids[0])
	var access1_id: String = String(access_ids[1])
	var access0_pos: Vector3 = sim2.call("GetLootNodePosition", access0_id) as Vector3
	var access1_pos: Vector3 = sim2.call("GetLootNodePosition", access1_id) as Vector3
	if access0_pos.is_equal_approx(Vector3.ZERO) or access1_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing loot node position for access_world_ids")
		return

	sim2.call("StageOperatorForBreachTest", "soldier-1", access0_pos)
	sim2.call("StageOperatorForBreachTest", "soldier-2", access1_pos)
	sim2.call("EnqueueInteractCommand", "soldier-1", access0_id)
	sim2.call("EnqueueInteractCommand", "soldier-2", access1_id)
	sim2.call("FinishHatchAndStepForTest", 4.0)
	if int(sim2.call("GetLootNodeItemCount", access0_id)) != 0 or int(sim2.call("GetLootNodeItemCount", access1_id)) != 0:
		_fail("Expected both access containers looted to 0 items")
		return

	_stage_all_soldiers_at(sim2, base_spawn)
	sim2.call("EnqueueExtractAllForTest")
	sim2.call("FinishHatchAndStepForTest", 0.5)
	if int(sim2.get("MissionOutcome")) != 1:
		_fail("Expected Night 3 extraction Victory (1), got " + str(sim2.get("MissionOutcome")))
		return
	if not bool(sim2.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Night 3")
		return

	raid2.queue_free()
	await process_frame
	await process_frame

	var graph_unlocked: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if not bool(graph_unlocked.get("is_headworks_vulnerable", false)):
		_fail("Expected is_headworks_vulnerable == true after collecting access leads: " + str(graph_unlocked))
		return

	if not bool(session.call("EquipArmouryPe8ForTest", "soldier-3")):
		_fail("EquipArmouryPe8ForTest('soldier-3') failed before climax raid")
		return
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed on Night 4 climax")
		return

	var pre_iter3: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid3: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid3)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter3):
		_fail("Night 4 climax navmesh did not bake")
		return

	var sim3: Node = raid3.get_node_or_null("SimulationHost")
	if sim3 == null or not bool(sim3.get("IsHeadworksVulnerable")):
		_fail("Expected IsHeadworksVulnerable == true in climax SimulationHost")
		return

	sim3.call("FinishHatchAndStepForTest", 0.05)
	sim3.call("StageOperatorForCombatTest", "soldier-3", hw_pos + Vector3(0.0, 0.0, 1.2))
	sim3.call("EnqueueUseKitItemAtForTest", "soldier-3", "pe8", hw_pos)
	sim3.call("FinishHatchAndStepForTest", 0.25)

	# Retreat to OB while PE8 delay fuse burns down to blast, then extract -> OperationVictory
	_stage_all_soldiers_at(sim3, base_spawn)
	sim3.call("FinishHatchAndStepForTest", 61.0)
	sim3.call("EnqueueExtractAllForTest")
	sim3.call("FinishHatchAndStepForTest", 0.5)
	if int(sim3.get("MissionOutcome")) != 1:
		_fail("Expected climax raid Victory (1), got " + str(sim3.get("MissionOutcome")))
		return
	if not bool(sim3.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on climax raid")
		return

	raid3.queue_free()
	await process_frame
	await process_frame

	var final_state: Dictionary = session.call("GetParishStateForTest") as Dictionary
	var final_graph: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	if int(final_state.get("outcome", -1)) != 1:
		_fail("Expected OperationOutcome.OperationVictory (1), got " + str(final_state))
		return
	if not bool(final_graph.get("is_headworks_destroyed", false)):
		_fail("Expected is_headworks_destroyed == true after climax victory, got " + str(final_graph))
		return

	print("PHASE04_CAMPAIGN_E2E_OK")
	quit(0)
