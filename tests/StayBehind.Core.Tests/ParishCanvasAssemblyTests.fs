module StayBehind.Core.Tests.ParishCanvasAssemblyTests

open System
open System.Collections.Generic
open System.Diagnostics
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

    let loadCtx = new StayBehindAssemblyContext(binDir)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

[<Fact>]
let ``Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let parishAssemblerPath = Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.cs")
    let geometryBuilderPath = Path.Combine(gameDir, "Scripts", "World", "ParishGeometryBuilder.cs")
    let raidAssemblerPath = Path.Combine(gameDir, "Scripts", "World", "RaidSceneAssembler.cs")
    let simHostPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")
    let sessionPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs")
    let raidHostPath = Path.Combine(gameDir, "Scenes", "Maps", "RaidHost.tscn")

    for path in [ parishAssemblerPath; geometryBuilderPath; raidAssemblerPath; simHostPath; sessionPath; raidHostPath ] do
        Assert.True(File.Exists(path), $"Expected file at {path}")
        let text = File.ReadAllText(path)
        Assert.DoesNotContain("BoxMesh", text)

    Assert.True(File.ReadAllLines(parishAssemblerPath).Length < 400, "ParishSceneAssembler.cs must stay < 400 lines")
    Assert.True(File.ReadAllLines(raidAssemblerPath).Length < 400, "RaidSceneAssembler.cs must stay < 400 lines")
    Assert.True(File.ReadAllLines(simHostPath).Length <= 450, "SimulationHost.cs must stay <= 450 lines")
    Assert.True(File.ReadAllLines(sessionPath).Length <= 450, "OperationSession.cs must stay <= 450 lines")

    let raidHostText = File.ReadAllText(raidHostPath)
    Assert.Contains("RaidSceneAssembler.cs", raidHostText)
    Assert.Contains("spike_woodland_approach.json", raidHostText)
    Assert.Contains("ParishSceneAssembler.cs", raidHostText)

    withStayBehindAssembly (fun _ asm ->
        let parishType = asm.GetType("StayBehind.World.ParishSceneAssembler", throwOnError = true)
        let raidType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        // Shared navmesh & breach helpers exposed on RaidSceneAssembler and ParishSceneAssembler
        Assert.NotNull(raidType.GetMethod("EnsureUnifiedNavigationMesh", publicStatic))
        Assert.NotNull(raidType.GetMethod("TryOpenBreachObstacleInRegion", publicStatic))
        Assert.NotNull(parishType.GetMethod("TryOpenBreachObstacle", publicInstance))
        Assert.NotNull(parishType.GetMethod("AssembleFromBlueprint", publicInstance))

        // Child Ground / GroundBody suppression predicate
        let suppressPred = parishType.GetMethod("ShouldSuppressChildGroundNode", publicStatic)
        Assert.NotNull(suppressPred)
        Assert.True(suppressPred.Invoke(null, [| box "Ground" |]) :?> bool)
        Assert.True(suppressPred.Invoke(null, [| box "GroundBody" |]) :?> bool)
        Assert.False(suppressPred.Invoke(null, [| box "WallsBody" |]) :?> bool)
        Assert.False(suppressPred.Invoke(null, [| box "" |]) :?> bool)

        // Breach node ID prefixing & idempotency
        let prefixMethod = parishType.GetMethod("PrefixBreachNodeId", publicStatic)
        Assert.NotNull(prefixMethod)
        Assert.Equal(
            "farmstead_poi:breach-farm-wire",
            prefixMethod.Invoke(null, [| box "farmstead_poi"; box "breach-farm-wire" |]) :?> string)
        Assert.Equal(
            "roadside_relay_poi:breach-relay-wire",
            prefixMethod.Invoke(null, [| box "roadside_relay_poi"; box "roadside_relay_poi:breach-relay-wire" |]) :?> string)

        // Session routing: Parish coordinator vs Legacy coordinator vs ExplicitSeed
        let shouldAssemble = parishType.GetMethod("ShouldAssembleParishForSession", publicStatic)
        Assert.NotNull(shouldAssemble)
        let parishCoord = coordType.GetMethod("CreateParish", publicStatic).Invoke(null, Array.empty)
        let legacyCoord = Activator.CreateInstance(coordType)
        Assert.True(shouldAssemble.Invoke(null, [| parishCoord; box 0u |]) :?> bool)
        Assert.False(shouldAssemble.Invoke(null, [| legacyCoord; box 0u |]) :?> bool)
        Assert.True(shouldAssemble.Invoke(null, [| legacyCoord; box 19u |]) :?> bool)

        // Chunk catalog covers WoodlandBase, Farmstead, RoadsideRelay
        let catalogMethod = parishType.GetMethod("BuildParishChunkSceneCatalog", publicStatic)
        Assert.NotNull(catalogMethod)
        let catalog = catalogMethod.Invoke(null, Array.empty) :?> IReadOnlyDictionary<string, string>
        Assert.Equal("res://Scenes/Chunks/WoodlandBaseChunk.tscn", catalog.["woodland_base"])
        Assert.Equal("res://Scenes/Chunks/FarmsteadPoiChunk.tscn", catalog.["farmstead_poi"])
        Assert.Equal("res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn", catalog.["roadside_relay_poi"]))

[<Fact>]
let ``Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_parish_canvas_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

func _fail(msg: String) -> void:
	printerr("PARISH_HEADLESS_FAIL: " + msg)
	quit(1)

func _seg_intersects_rect2(ax: float, az: float, bx: float, bz: float, rect: Rect2) -> bool:
	var min_x: float = rect.position.x
	var max_x: float = rect.position.x + rect.size.x
	var min_z: float = rect.position.y
	var max_z: float = rect.position.y + rect.size.y
	var t_min: float = 0.0
	var t_max: float = 1.0
	var dx: float = bx - ax
	var dz: float = bz - az

	var pairs: Array[Array] = [
		[-dx, ax - min_x],
		[dx, max_x - ax],
		[-dz, az - min_z],
		[dz, max_z - az]
	]
	for pair: Array in pairs:
		var p: float = float(pair[0])
		var q: float = float(pair[1])
		if absf(p) <= 0.00001:
			if q < 0.0:
				return false
		else:
			var r: float = q / p
			if p < 0.0:
				if r > t_max:
					return false
				if r > t_min:
					t_min = r
			else:
				if r < t_min:
					return false
				if r < t_max:
					t_max = r
	return t_min <= t_max

func _find_breach_node(root_node: Node, target_id: String) -> Node:
	if root_node.has_meta("breach_node_id") and String(root_node.get_meta("breach_node_id")) == target_id:
		return root_node
	for child: Node in root_node.get_children():
		var found: Node = _find_breach_node(child, target_id)
		if found != null:
			return found
	return null

func _find_first_collision_shape(node: Node) -> CollisionShape3D:
	if node is CollisionShape3D:
		return node as CollisionShape3D
	for child: Node in node.get_children():
		var found: CollisionShape3D = _find_first_collision_shape(child)
		if found != null:
			return found
	return null

func _assert_child_ground_suppressed(chunk_node: Node, label: String) -> void:
	var g: Node = chunk_node.get_node_or_null("Ground")
	if g == null:
		g = chunk_node.get_node_or_null("GroundBody")
	if g == null:
		_fail("Expected Ground/GroundBody under chunk " + label)
		return
	if g is StaticBody3D:
		var sb: StaticBody3D = g as StaticBody3D
		if sb.collision_layer != 0:
			_fail(label + " Ground collision_layer expected 0, got " + str(sb.collision_layer))
	var mesh_node: MeshInstance3D = g.get_node_or_null("TerrainMesh") as MeshInstance3D
	if mesh_node != null and mesh_node.visible:
		_fail(label + " Ground TerrainMesh should be hidden")
	var cs: CollisionShape3D = _find_first_collision_shape(g)
	if cs == null or not cs.disabled:
		_fail(label + " Ground CollisionShape3D should be disabled")

func _initialize() -> void:
	call_deferred("_run_checks")

func _run_checks() -> void:
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	var queued_ok: bool = bool(session.call("StartParishSeededRaidForTest", 19))
	if not queued_ok:
		_fail("StartParishSeededRaidForTest(19) returned false")
		return

	var nav_map: RID = get_root().get_world_3d().get_navigation_map()
	var pre_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)

	var packed: PackedScene = ResourceLoader.load("res://Scenes/Maps/RaidHost.tscn") as PackedScene
	if packed == null:
		_fail("Could not load res://Scenes/Maps/RaidHost.tscn")
		return

	var raid1: Node3D = packed.instantiate() as Node3D
	get_root().add_child(raid1)
	await process_frame
	await process_frame

	var parish_asm: Node = raid1.get_node_or_null("ParishSceneAssembler")
	if parish_asm == null:
		_fail("RaidHost missing ParishSceneAssembler")
		return

	var summary: Dictionary = parish_asm.call("GetAssembledSummaryForTest") as Dictionary
	if not bool(summary.get("has_definition", false)):
		_fail("ParishSceneAssembler did not assemble blueprint")
		return

	var b_min: Vector2 = summary.get("bounds_min", Vector2.ZERO) as Vector2
	var b_max: Vector2 = summary.get("bounds_max", Vector2.ZERO) as Vector2
	if not b_min.is_equal_approx(Vector2(-90.0, -120.0)) or not b_max.is_equal_approx(Vector2(90.0, 120.0)):
		_fail("Unexpected parish bounds: " + str(b_min) + " .. " + str(b_max))
		return

	var house_count: int = int(summary.get("house_shell_count", 0))
	var road_count: int = int(summary.get("road_segment_count", 0))
	if house_count <= 0 or road_count <= 0:
		_fail("Expected positive house_shell_count and road_segment_count, got " + str(house_count) + " / " + str(road_count))
		return

	# Check camera rig & fog bounds
	var cam_rig: Node3D = raid1.get_node_or_null("IsometricCameraRig") as Node3D
	if cam_rig == null:
		_fail("Missing IsometricCameraRig")
		return
	var cam_min_x: float = float(cam_rig.get("BoundsMinX"))
	var cam_max_x: float = float(cam_rig.get("BoundsMaxX"))
	var cam_min_z: float = float(cam_rig.get("BoundsMinZ"))
	var cam_max_z: float = float(cam_rig.get("BoundsMaxZ"))
	if absf(cam_min_x - (-88.0)) > 0.01 or absf(cam_max_x - 88.0) > 0.01 or absf(cam_min_z - (-118.0)) > 0.01 or absf(cam_max_z - 118.0) > 0.01:
		_fail("Unexpected IsometricCameraRig bounds: " + str([cam_min_x, cam_max_x, cam_min_z, cam_max_z]))
		return

	var fog: Node = raid1.get_node_or_null("FogOfWarRenderer")
	if fog == null:
		_fail("Missing FogOfWarRenderer")
		return
	var cells_x: int = int(fog.get("CellsX"))
	var cells_z: int = int(fog.get("CellsZ"))
	if cells_x != 360 or cells_z != 480:
		_fail("Expected FogOfWarRenderer 360x480 cells, got " + str(cells_x) + "x" + str(cells_z))
		return

	# Verify unified GroundBody and suppressed child chunk grounds
	var nav_region: NavigationRegion3D = raid1.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var ground_body: StaticBody3D = nav_region.get_node_or_null("GroundBody") as StaticBody3D
	if ground_body == null or ground_body.collision_layer != 1:
		_fail("Missing unified GroundBody on layer 1")
		return

	for chunk_name: String in ["woodland_base", "farmstead_poi", "roadside_relay_poi"]:
		var chunk_node: Node = nav_region.get_node_or_null(chunk_name)
		if chunk_node == null:
			_fail("Missing POI chunk under NavigationRegion3D: " + chunk_name)
			return
		_assert_child_ground_suppressed(chunk_node, chunk_name)

	# Verify namespaced breach metadata
	var farm_wire: Node = _find_breach_node(nav_region, "farmstead_poi:breach-farm-wire")
	var relay_wire: Node = _find_breach_node(nav_region, "roadside_relay_poi:breach-relay-wire")
	if farm_wire == null or relay_wire == null:
		_fail("Missing namespaced breach_node_id metadata on farm/relay wire obstacles")
		return

	# Wait for NavigationServer3D map iteration to advance past pre_iter
	var cur_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var wait_frames: int = 0
	while cur_iter <= pre_iter and wait_frames < 120:
		await physics_frame
		cur_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		wait_frames += 1
	if cur_iter <= pre_iter:
		_fail("NavigationServer3D.map_get_iteration_id did not advance (" + str(pre_iter) + " -> " + str(cur_iter) + ")")
		return

	# Verify continuous paths from woodland OB spawn to Farmstead & RoadsideRelay without entering BUA house shells
	var base_spawn: Vector3 = summary.get("base_spawn", Vector3.ZERO) as Vector3
	var farm_approach: Vector3 = summary.get("farmstead_approach", Vector3.ZERO) as Vector3
	var relay_approach: Vector3 = summary.get("relay_approach", Vector3.ZERO) as Vector3
	var house_aabbs: Array = summary.get("house_aabbs", []) as Array

	var farm_path: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, base_spawn, farm_approach, true)
	var relay_path: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, base_spawn, relay_approach, true)
	if farm_path.size() < 2:
		_fail("Expected non-empty nav path to Farmstead, got size " + str(farm_path.size()))
		return
	if relay_path.size() < 2:
		_fail("Expected non-empty nav path to RoadsideRelay, got size " + str(relay_path.size()))
		return
	if farm_path[farm_path.size() - 1].distance_to(farm_approach) > 3.0:
		_fail("Farmstead path did not reach approach point: end=" + str(farm_path[farm_path.size() - 1]) + " target=" + str(farm_approach))
		return
	if relay_path[relay_path.size() - 1].distance_to(relay_approach) > 3.0:
		_fail("RoadsideRelay path did not reach approach point: end=" + str(relay_path[relay_path.size() - 1]) + " target=" + str(relay_approach))
		return

	for p_path: PackedVector3Array in [farm_path, relay_path]:
		for idx: int in range(p_path.size() - 1):
			var a: Vector3 = p_path[idx]
			var b: Vector3 = p_path[idx + 1]
			for rect_var: Variant in house_aabbs:
				var rect: Rect2 = rect_var as Rect2
				if _seg_intersects_rect2(a.x, a.z, b.x, b.z, rect):
					_fail("Path segment " + str(a) + " -> " + str(b) + " intersected BUA house shell " + str(rect))
					return

	# Verify BreachOpened opens ONLY farmstead_poi:breach-farm-wire and re-bakes navmesh
	var sim_host: Node = raid1.get_node_or_null("SimulationHost")
	if sim_host == null:
		_fail("Missing SimulationHost")
		return
	sim_host.call("FinishHatchAndStepForTest", 0.05)

	var pre_breach_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var farm_wire_pos: Vector3 = sim_host.call("GetTacticalFixturePosition", "farmstead_poi:breach-farm-wire") as Vector3
	sim_host.call("StageOperatorForBreachTest", "soldier-1", farm_wire_pos + Vector3(0.0, 0.0, 1.0))
	sim_host.call("EnqueueInteractCommand", "soldier-1", "farmstead_poi:breach-farm-wire")
	sim_host.call("FinishHatchAndStepForTest", 2.5)

	var post_breach_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var b_wait: int = 0
	while post_breach_iter <= pre_breach_iter and b_wait < 60:
		await physics_frame
		post_breach_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		b_wait += 1
	if post_breach_iter <= pre_breach_iter:
		_fail("Navmesh did not re-bake on BreachOpened")
		return

	var farm_wire_cs: CollisionShape3D = _find_first_collision_shape(farm_wire)
	var relay_wire_cs: CollisionShape3D = _find_first_collision_shape(relay_wire)
	if farm_wire_cs == null or not farm_wire_cs.disabled:
		_fail("farmstead_poi:breach-farm-wire should be disabled after breach")
		return
	if relay_wire_cs == null or relay_wire_cs.disabled:
		_fail("roadside_relay_poi:breach-relay-wire should remain enabled when only farmstead wire was breached")
		return

	# Day 1 -> loot farmstead_poi:loot-barn -> extract -> Day 2 -> verify identical coordinates & looted state
	var pre_loot_count: int = int(sim_host.call("GetLootNodeItemCount", "farmstead_poi:loot-barn"))
	if pre_loot_count <= 0:
		_fail("Expected positive loot count in farmstead_poi:loot-barn on Day 1, got " + str(pre_loot_count))
		return

	var loot_pos: Vector3 = sim_host.call("GetLootNodePosition", "farmstead_poi:loot-barn") as Vector3
	sim_host.call("StageOperatorForBreachTest", "soldier-1", loot_pos)
	sim_host.call("EnqueueInteractCommand", "soldier-1", "farmstead_poi:loot-barn")
	sim_host.call("FinishHatchAndStepForTest", 3.0)
	if int(sim_host.call("GetLootNodeItemCount", "farmstead_poi:loot-barn")) != 0:
		_fail("Expected farmstead_poi:loot-barn to be looted empty on Day 1")
		return

	sim_host.call("StageOperatorForBreachTest", "soldier-1", base_spawn)
	sim_host.call("StageOperatorForBreachTest", "soldier-2", base_spawn)
	sim_host.call("EnqueueExtractAllForTest")
	sim_host.call("FinishHatchAndStepForTest", 0.5)

	if int(sim_host.get("MissionOutcome")) != 1:
		_fail("Expected MissionOutcome == 1 (Victory) after extraction, got " + str(sim_host.get("MissionOutcome")))
		return
	if not bool(sim_host.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid returned false on Day 1")
		return
	if int(session.call("GetOperationDayForTest")) != 1:
		_fail("Expected Operation Day == 1 (same night) after Day 1 extraction fold, got " + str(session.call("GetOperationDayForTest")))
		return
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest returned false on Day 1 sortie 2")
		return

	raid1.queue_free()
	await process_frame
	await process_frame

	var raid2: Node3D = packed.instantiate() as Node3D
	get_root().add_child(raid2)
	await process_frame
	await process_frame

	var parish_asm2: Node = raid2.get_node_or_null("ParishSceneAssembler")
	var summary2: Dictionary = parish_asm2.call("GetAssembledSummaryForTest") as Dictionary
	var sim_host2: Node = raid2.get_node_or_null("SimulationHost")

	if not (summary.get("woodland_origin") as Vector3).is_equal_approx(summary2.get("woodland_origin") as Vector3):
		_fail("Woodland origin mismatch between Day 1 and Day 2")
		return
	if not (summary.get("farmstead_origin") as Vector3).is_equal_approx(summary2.get("farmstead_origin") as Vector3):
		_fail("Farmstead origin mismatch between Day 1 and Day 2")
		return
	if not (summary.get("relay_origin") as Vector3).is_equal_approx(summary2.get("relay_origin") as Vector3):
		_fail("Relay origin mismatch between Day 1 and Day 2")
		return
	if int(sim_host2.call("GetLootNodeItemCount", "farmstead_poi:loot-barn")) != 0:
		_fail("Day-1 looted farmstead_poi:loot-barn was not preserved empty on Day 2")
		return

	raid2.queue_free()
	await process_frame
	print("PARISH_HEADLESS_OK")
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
        let exited = proc.WaitForExit(45_000)
        if not exited then
            try proc.Kill(true) with _ -> ()
        let stdout = outTask.GetAwaiter().GetResult()
        let stderr = errTask.GetAwaiter().GetResult()
        Assert.True(exited, $"Godot headless verification timed out.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
        Assert.True(
            proc.ExitCode = 0 && stdout.Contains("PARISH_HEADLESS_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)
