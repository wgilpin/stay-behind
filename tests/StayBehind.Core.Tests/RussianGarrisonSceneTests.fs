module StayBehind.Core.Tests.RussianGarrisonSceneTests

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open StayBehind.Core.Tests.UpgradedPoiRoutesTests
open Xunit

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

let private hasMetaValue (body: string) (metaKey: string) (expectedValue: string) =
    body.Contains($"metadata/{metaKey} = \"{expectedValue}\"", StringComparison.Ordinal)

let private hasAnyMetaKey (body: string) (metaKey: string) =
    body.Contains($"metadata/{metaKey} =", StringComparison.Ordinal)

let private getDoorGapXFromPiers (origins: Map<string, Vec3>) (subs: Map<string, string * string>) (pierA: TscnNode) (pierB: TscnNode) =
    let centerA = nodeLocalCenter origins pierA
    let centerB = nodeLocalCenter origins pierB
    let sizeA = parseBoxShapeSize subs pierA.Body |> Option.get
    let sizeB = parseBoxShapeSize subs pierB.Body |> Option.get
    let leftPier, leftSize, rightPier, rightSize =
        if centerA.X < centerB.X then centerA, sizeA, centerB, sizeB
        else centerB, sizeB, centerA, sizeA
    (rightPier.X - rightSize.X * 0.5f) - (leftPier.X + leftSize.X * 0.5f)

let private getDoorGapZFromPiers (origins: Map<string, Vec3>) (subs: Map<string, string * string>) (pierA: TscnNode) (pierB: TscnNode) =
    let centerA = nodeLocalCenter origins pierA
    let centerB = nodeLocalCenter origins pierB
    let sizeA = parseBoxShapeSize subs pierA.Body |> Option.get
    let sizeB = parseBoxShapeSize subs pierB.Body |> Option.get
    let northPier, northSize, southPier, southSize =
        if centerA.Z < centerB.Z then centerA, sizeA, centerB, sizeB
        else centerB, sizeB, centerA, sizeA
    (southPier.Z - southSize.Z * 0.5f) - (northPier.Z + northSize.Z * 0.5f)

[<Fact>]
let ``RussianGarrisonPoiChunk_authors_gate_breaches_HQ_lintel_sabotage_fixtures_occupation_tags_and_zero_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let garrisonPath = Path.Combine(gameDir, "Scenes", "Chunks", "RussianGarrisonPoiChunk.tscn")
    let parishAsmPath = Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.cs")

    Assert.True(File.Exists(garrisonPath), $"Expected RussianGarrisonPoiChunk.tscn at {garrisonPath}")

    let garrisonText = File.ReadAllText(garrisonPath)
    let parishAsmText = File.ReadAllText(parishAsmPath)

    // AC-1: Zero BoxMesh in RussianGarrisonPoiChunk.tscn and ParishSceneAssembler.cs
    Assert.DoesNotContain("BoxMesh", garrisonText)
    Assert.DoesNotContain("BoxMesh", parishAsmText)

    let nodes = parseTscnNodes garrisonText
    let subs = parseSubResourceBlocks garrisonText
    let origins = buildParentOrigins nodes
    let root = nodes |> List.head

    // AC-1: 60m x 60m chunk [-30..30] with metadata/chunk_id = "russian_garrison_poi"
    Assert.True(hasMetaValue root.Body "chunk_id" "russian_garrison_poi", "RussianGarrisonPoiChunk root must declare metadata/chunk_id = \"russian_garrison_poi\"")
    Assert.Contains("metadata/bounds_min = Vector2(-30, -30)", root.Body)
    Assert.Contains("metadata/bounds_max = Vector2(30, 30)", root.Body)

    // AC-1: 1 gate QrfEntryAnchor (Kind = 7) with >= 6m unobstructed gate width
    let qrfAnchors = nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 7)
    Assert.Single(qrfAnchors) |> ignore
    let gatePos = nodeLocalCenter origins qrfAnchors.Head
    Assert.InRange(gatePos.X, -2.0f, 2.0f)
    Assert.True(gatePos.Z <= -20.0f && gatePos.Z >= -28.0f, $"Expected gate QrfEntryAnchor near south/road perimeter z in [-28..-20], got {gatePos}")

    // Verify no non-ground CollisionShape3D overlaps the 6.5m x 7m gate apron around QrfEntryAnchor
    let gateApronClear =
        nodes
        |> List.filter (fun n ->
            n.NodeType = "CollisionShape3D"
            && not (n.Parent.Contains("Ground", StringComparison.OrdinalIgnoreCase))
            && not (n.Parent.Contains("Floor", StringComparison.OrdinalIgnoreCase))
            && not (n.Parent.Contains("Cutaway", StringComparison.OrdinalIgnoreCase)))
        |> List.forall (fun cs ->
            match parseBoxShapeSize subs cs.Body with
            | Some sz ->
                let c = nodeLocalCenter origins cs
                let overlapsX = abs (c.X - gatePos.X) < (sz.X * 0.5f + 3.0f)
                let overlapsZ = abs (c.Z - gatePos.Z) < (sz.Z * 0.5f + 3.0f)
                not (overlapsX && overlapsZ)
            | None -> true)
    Assert.True(gateApronClear, "Gate apron around QrfEntryAnchor must provide >= 6m clear width without colliding obstacles")

    // AC-1: 1 WireFenceBreach (Kind = 12) + matching metadata/breach_node_id obstacle
    let wireAnchors = nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 12)
    Assert.Single(wireAnchors) |> ignore
    let wireBreachId = tryGetStringProp wireAnchors.Head.Body "AnchorId" |> Option.defaultValue ""
    Assert.False(String.IsNullOrWhiteSpace(wireBreachId))
    Assert.True(
        nodes |> List.exists (fun n -> n.NodeType = "StaticBody3D" && hasMetaValue n.Body "breach_node_id" wireBreachId),
        $"Expected StaticBody3D obstacle with metadata/breach_node_id = \"{wireBreachId}\"")

    // AC-1: 1 LockedDoorBreach (Kind = 13) + matching metadata/breach_node_id obstacle
    let doorAnchors = nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 13)
    Assert.Single(doorAnchors) |> ignore
    let doorBreachId = tryGetStringProp doorAnchors.Head.Body "AnchorId" |> Option.defaultValue ""
    Assert.False(String.IsNullOrWhiteSpace(doorBreachId))
    Assert.True(
        nodes |> List.exists (fun n -> n.NodeType = "StaticBody3D" && hasMetaValue n.Body "breach_node_id" doorBreachId),
        $"Expected StaticBody3D obstacle with metadata/breach_node_id = \"{doorBreachId}\"")

    // AC-1: HQ building compatibility & front/side doorway clearances >= 2.35m x >= 1.4m
    Assert.Contains("RoofCutawayController.cs", garrisonText)
    Assert.True(nodes |> List.exists (fun n -> n.Name = "RoofVisual"), "Expected RoofVisual node in RussianGarrisonPoiChunk.tscn")
    Assert.True(nodes |> List.exists (fun n -> n.Name = "WallsBody"), "Expected WallsBody node in RussianGarrisonPoiChunk.tscn")

    let frontPierW = nodes |> List.find (fun n -> n.Name = "FrontWallWest")
    let frontPierE = nodes |> List.find (fun n -> n.Name = "FrontWallEast")
    let frontLintel = nodes |> List.find (fun n -> n.Name = "FrontDoorLintel")
    let frontGap = getDoorGapXFromPiers origins subs frontPierW frontPierE
    let frontLintelCenter = nodeLocalCenter origins frontLintel
    let frontLintelSize = parseBoxShapeSize subs frontLintel.Body |> Option.get
    let frontClearHeight = frontLintelCenter.Y - frontLintelSize.Y * 0.5f
    Assert.True(frontGap >= 1.4f, $"HQ front doorway width {frontGap:F2}m < 1.4m")
    Assert.True(frontClearHeight >= 2.35f, $"HQ front doorway lintel bottom {frontClearHeight:F2}m < 2.35m")

    let sidePierN = nodes |> List.find (fun n -> n.Name = "EastWallNorth")
    let sidePierS = nodes |> List.find (fun n -> n.Name = "EastWallSouth")
    let sideLintel = nodes |> List.find (fun n -> n.Name = "SideDoorLintel")
    let sideGap = getDoorGapZFromPiers origins subs sidePierN sidePierS
    let sideLintelCenter = nodeLocalCenter origins sideLintel
    let sideLintelSize = parseBoxShapeSize subs sideLintel.Body |> Option.get
    let sideClearHeight = sideLintelCenter.Y - sideLintelSize.Y * 0.5f
    Assert.True(sideGap >= 1.4f, $"HQ side doorway width {sideGap:F2}m < 1.4m")
    Assert.True(sideClearHeight >= 2.35f, $"HQ side doorway lintel bottom {sideClearHeight:F2}m < 2.35m")

    // AC-1: Sabotage fixtures garrison-fuel-depot (Kind = 15) and garrison-hq-dump (Kind = 14)
    let fuelNode = nodes |> List.tryFind (fun n -> tryGetStringProp n.Body "AnchorId" = Some "garrison-fuel-depot")
    let hqDumpNode = nodes |> List.tryFind (fun n -> tryGetStringProp n.Body "AnchorId" = Some "garrison-hq-dump")
    Assert.True(fuelNode.IsSome, "Expected garrison-fuel-depot ChunkAnchorNode")
    Assert.True(hqDumpNode.IsSome, "Expected garrison-hq-dump ChunkAnchorNode")
    Assert.Equal(Some 15, tryGetIntProp fuelNode.Value.Body "Kind")
    Assert.Equal(Some 14, tryGetIntProp hqDumpNode.Value.Body "Kind")
    Assert.False(String.IsNullOrWhiteSpace(defaultArg (tryGetStringProp fuelNode.Value.Body "FixtureLabel") ""))
    Assert.False(String.IsNullOrWhiteSpace(defaultArg (tryGetStringProp hqDumpNode.Value.Body "FixtureLabel") ""))

    // AC-1: >= 4 armoured sentry spawns with distinct patrol-* / sweep-* IDs
    let bivouacIds =
        nodes
        |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 3)
        |> List.choose (fun n -> tryGetStringProp n.Body "AnchorId")
    let sweepIds =
        nodes
        |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 4)
        |> List.choose (fun n -> tryGetStringProp n.Body "AnchorId")
    Assert.True(bivouacIds.Length + sweepIds.Length >= 4, $"Expected >= 4 sentry spawns, found {bivouacIds.Length + sweepIds.Length}")
    Assert.All(bivouacIds, fun id -> Assert.StartsWith("patrol-", id))
    Assert.All(sweepIds, fun id -> Assert.StartsWith("sweep-", id))
    let allSentryIds = bivouacIds @ sweepIds
    Assert.Equal(allSentryIds.Length, (allSentryIds |> List.distinct).Length)

    // AC-1: >= 2 LootAnchor nodes (Kind = 9)
    let lootIds =
        nodes
        |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 9)
        |> List.choose (fun n -> tryGetStringProp n.Body "AnchorId")
    Assert.True(lootIds.Length >= 2, $"Expected >= 2 LootAnchor nodes, found {lootIds.Length}")
    Assert.Contains("loot-garrison-armoury", lootIds)
    Assert.Contains("loot-garrison-stores", lootIds)

    // AC-1: metadata/occupation_id tags on Russian fortifications/vehicles/wire
    let occNodes = nodes |> List.filter (fun n -> hasAnyMetaKey n.Body "occupation_id")
    Assert.True(occNodes.Length >= 4, $"Expected >= 4 nodes tagged with metadata/occupation_id, found {occNodes.Length}")
    Assert.True(occNodes |> List.exists (fun n -> hasMetaValue n.Body "breach_node_id" wireBreachId), "Wire obstacle must carry metadata/occupation_id")

    // AC-1: ParishSceneAssembler registers russian_garrison_poi and mounts it with required: true
    Assert.Contains("PlaceChunk(navigationRegion, blueprint.RussianGarrison, chunkCatalog, descriptors, required: true)", parishAsmText)
    withStayBehindAssembly (fun _ asm ->
        let parishType = asm.GetType("StayBehind.World.ParishSceneAssembler", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let catalog = parishType.GetMethod("BuildParishChunkSceneCatalog", publicStatic).Invoke(null, Array.empty) :?> IReadOnlyDictionary<string, string>
        Assert.Equal("res://Scenes/Chunks/RussianGarrisonPoiChunk.tscn", catalog.["russian_garrison_poi"]))

[<Fact>]
let ``Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_russian_garrison_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

func _fail(msg: String) -> void:
	printerr("GARRISON_HEADLESS_FAIL: " + msg)
	quit(1)

func _find_node_by_meta(root_node: Node, meta_key: String, target_val: String) -> Node3D:
	if root_node is Node3D and root_node.has_meta(meta_key) and String(root_node.get_meta(meta_key)) == target_val:
		return root_node as Node3D
	for child: Node in root_node.get_children():
		var found: Node3D = _find_node_by_meta(child, meta_key, target_val)
		if found != null:
			return found
	return null

func _collect_occ_nodes(root_node: Node, results: Array) -> void:
	if root_node is Node3D and root_node.has_meta("occupation_id"):
		results.append(root_node)
	for child: Node in root_node.get_children():
		_collect_occ_nodes(child, results)

func _initialize() -> void:
	call_deferred("_run_checks")

func _run_checks() -> void:
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	if not bool(session.call("StartParishSeededRaidForTest", 23)):
		_fail("StartParishSeededRaidForTest(23) returned false")
		return

	var nav_map: RID = get_root().get_world_3d().get_navigation_map()
	var pre_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)

	var packed: PackedScene = ResourceLoader.load("res://Scenes/Maps/RaidHost.tscn") as PackedScene
	if packed == null:
		_fail("Could not load res://Scenes/Maps/RaidHost.tscn")
		return

	var raid: Node3D = packed.instantiate() as Node3D
	get_root().add_child(raid)
	await process_frame
	await process_frame

	var nav_region: NavigationRegion3D = raid.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var parish_asm: Node = raid.get_node_or_null("ParishSceneAssembler")
	var sim_host: Node = raid.get_node_or_null("SimulationHost")
	var fog: Node = raid.get_node_or_null("FogOfWarRenderer")
	if nav_region == null or parish_asm == null or sim_host == null or fog == null:
		_fail("Missing required RaidHost child nodes")
		return

	var cur_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var wait_frames: int = 0
	while cur_iter <= pre_iter and wait_frames < 120:
		await physics_frame
		cur_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		wait_frames += 1
	if cur_iter <= pre_iter:
		_fail("NavigationServer3D.map_get_iteration_id did not advance")
		return

	# AC-2: russian_garrison_poi instantiated >= 150m XZ from woodland_base
	var garrison_chunk: Node3D = nav_region.get_node_or_null("russian_garrison_poi") as Node3D
	if garrison_chunk == null:
		_fail("Missing russian_garrison_poi under NavigationRegion3D")
		return

	var summary: Dictionary = parish_asm.call("GetAssembledSummaryForTest") as Dictionary
	if not bool(summary.get("has_garrison_qrf_anchor", false)):
		_fail("Summary missing has_garrison_qrf_anchor == true")
		return

	var woodland_origin: Vector3 = summary.get("woodland_origin", Vector3.ZERO) as Vector3
	var garrison_origin: Vector3 = summary.get("garrison_origin", Vector3.ZERO) as Vector3
	var garrison_qrf: Vector3 = summary.get("garrison_qrf_anchor", Vector3.ZERO) as Vector3
	var base_spawn: Vector3 = summary.get("base_spawn", Vector3.ZERO) as Vector3
	var farm_origin: Vector3 = summary.get("farmstead_origin", Vector3.ZERO) as Vector3
	var farm_approach: Vector3 = summary.get("farmstead_approach", Vector3.ZERO) as Vector3
	var relay_approach: Vector3 = summary.get("relay_approach", Vector3.ZERO) as Vector3

	var ob_garrison_dist: float = Vector2(woodland_origin.x, woodland_origin.z).distance_to(Vector2(garrison_origin.x, garrison_origin.z))
	if ob_garrison_dist < 150.0:
		_fail("Expected >= 150m XZ separation between woodland_base and russian_garrison_poi, got " + str(ob_garrison_dist))
		return

	# Ensure Day-1 fog visibility update runs while squad is still at woodland OB
	sim_host.call("FinishHatchAndStepForTest", 0.05)
	await process_frame

	# AC-2: metadata/occupation_id props under russian_garrison_poi start Visible == false while pre-war HQ shell stays Visible == true
	var garrison_occ_nodes: Array = []
	_collect_occ_nodes(garrison_chunk, garrison_occ_nodes)
	if garrison_occ_nodes.size() < 4:
		_fail("Expected >= 4 occupation_id nodes under russian_garrison_poi, got " + str(garrison_occ_nodes.size()))
		return
	for occ_var: Variant in garrison_occ_nodes:
		var occ_node: Node3D = occ_var as Node3D
		if occ_node.visible:
			_fail("Expected Day-1 distant garrison occupation_id prop " + occ_node.name + " to start Visible == false")
			return

	var hq_building: Node3D = garrison_chunk.get_node_or_null("GarrisonHqBuilding") as Node3D
	if hq_building == null or not hq_building.visible:
		_fail("Expected pre-war GarrisonHqBuilding shell to stay Visible == true in dimmed Day-1 fog")
		return
	if float(fog.call("GetExploredAt", garrison_origin.x, garrison_origin.z)) < 0.99:
		_fail("Expected dimmed Day-1 fog GetExploredAt == 1.0 over RussianGarrison")
		return

	# AC-2: Continuous navmesh paths from GarrisonQrfAnchor to Farmstead, RoadsideRelay, woodland OB ring, and inside HQ room
	var hq_armoury_pos: Vector3 = sim_host.call("GetLootNodePosition", "russian_garrison_poi:loot-garrison-armoury") as Vector3
	if hq_armoury_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing russian_garrison_poi:loot-garrison-armoury position")
		return

	var targets: Array = [
		["Farmstead", farm_approach, 3.0],
		["RoadsideRelay", relay_approach, 3.0],
		["WoodlandOB", base_spawn + Vector3(0.0, 0.0, -10.0), 3.0],
		["GarrisonHQ", hq_armoury_pos, 1.5]
	]
	for entry_var: Variant in targets:
		var entry: Array = entry_var as Array
		var label: String = String(entry[0])
		var dest: Vector3 = entry[1] as Vector3
		var tol: float = float(entry[2])
		var nav_path: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, garrison_qrf, dest, true)
		if nav_path.size() < 2 or nav_path[nav_path.size() - 1].distance_to(dest) > tol:
			_fail("Navmesh path from GarrisonQrfAnchor to " + label + " failed: size=" + str(nav_path.size()) + " target=" + str(dest))
			return

	# AC-3: Fire loud contact near Farmstead (>85m from RoadsideRelay and RussianGarrison) and complete 25s QRF countdown
	var contact_pos: Vector3 = farm_approach.move_toward(farm_origin, 10.0)
	sim_host.call("StageOperatorForCombatTest", "soldier-1", farm_approach)
	sim_host.call("EnqueueThrowGrenadeCommand", "soldier-1", contact_pos)
	sim_host.call("FinishHatchAndStepForTest", 2.0)

	if not bool(sim_host.get("HasQrfTimer")):
		_fail("Expected QRF timer to trigger after loud frag contact near Farmstead")
		return
	var qrf_rem: float = float(sim_host.get("QrfRemainingSeconds"))
	if qrf_rem <= 0.0 or qrf_rem > 25.5:
		_fail("Expected ~25s parish QRF countdown, got " + str(qrf_rem))
		return

	# Advance past 25s QRF countdown
	sim_host.call("FinishHatchAndStepForTest", 25.0)
	await physics_frame

	# RoadsideRelay sentry must remain Patrolling (Posture == 0)
	var relay_posture: int = int(sim_host.call("GetPatrolPosture", "roadside_relay_poi:patrol-1"))
	if relay_posture != 0:
		_fail("Expected distant roadside_relay_poi:patrol-1 to remain Patrolling (0), got " + str(relay_posture))
		return

	# 8 armoured patrol-qrf-w1-1..8 spawned on walkable navmesh near GarrisonQrfAnchor
	var spawn_positions: Dictionary = {}
	var space_state: PhysicsDirectSpaceState3D = raid.get_world_3d().direct_space_state
	for i: int in range(1, 9):
		var qid: String = "patrol-qrf-w1-" + str(i)
		var qhp: int = int(sim_host.call("GetPatrolHp", qid))
		if qhp <= 0:
			_fail("Expected living QRF trooper " + qid + ", got hp=" + str(qhp))
			return
		if not bool(sim_host.call("IsPatrolArmoured", qid)):
			_fail("Expected QRF trooper " + qid + " to be armoured")
			return
		var qpos: Vector3 = sim_host.call("GetPatrolPosition", qid) as Vector3
		var gate_xz_dist: float = Vector2(qpos.x, qpos.z).distance_to(Vector2(garrison_qrf.x, garrison_qrf.z))
		if gate_xz_dist > 6.5:
			_fail("QRF trooper " + qid + " spawned too far from GarrisonQrfAnchor: " + str(gate_xz_dist))
			return
		var nav_pt: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, qpos)
		if Vector2(nav_pt.x, nav_pt.z).distance_to(Vector2(qpos.x, qpos.z)) > 0.6:
			_fail("QRF trooper " + qid + " not on walkable navmesh: pos=" + str(qpos) + " closest=" + str(nav_pt))
			return
		var pt_query: PhysicsPointQueryParameters3D = PhysicsPointQueryParameters3D.new()
		pt_query.position = Vector3(qpos.x, 0.8, qpos.z)
		pt_query.collision_mask = 4 | 16
		var hits: Array = space_state.intersect_point(pt_query, 4)
		if hits.size() > 0:
			_fail("QRF trooper " + qid + " clipped obstacle at " + str(qpos))
			return
		spawn_positions[qid] = qpos

	# Step physics so 8-man QRF column advances southward along parish road toward Farmstead
	sim_host.call("FinishHatchAndStepForTest", 4.0)
	await physics_frame

	var moved_south_count: int = 0
	for i: int in range(1, 9):
		var qid: String = "patrol-qrf-w1-" + str(i)
		var start_p: Vector3 = spawn_positions[qid] as Vector3
		var after_p: Vector3 = sim_host.call("GetPatrolPosition", qid) as Vector3
		if after_p.z > start_p.z + 1.5:
			moved_south_count += 1
	if moved_south_count != 8:
		_fail("Expected all 8 QRF troopers to march south along parish road, moved_south_count=" + str(moved_south_count))
		return

	# AC-2: Wire breach pathing after TryOpenBreachObstacle
	var pre_breach_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	if not bool(parish_asm.call("TryOpenBreachObstacle", "russian_garrison_poi:breach-garrison-wire")):
		_fail("TryOpenBreachObstacle failed for russian_garrison_poi:breach-garrison-wire")
		return
	var post_breach_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var b_wait: int = 0
	while post_breach_iter <= pre_breach_iter and b_wait < 120:
		await physics_frame
		post_breach_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		b_wait += 1
	if post_breach_iter <= pre_breach_iter:
		_fail("Navmesh did not re-bake after opening garrison wire breach")
		return

	var wire_node: Node3D = _find_node_by_meta(nav_region, "breach_node_id", "russian_garrison_poi:breach-garrison-wire")
	if wire_node == null:
		_fail("Missing russian_garrison_poi:breach-garrison-wire node")
		return
	var wire_outside: Vector3 = garrison_chunk.to_global(Vector3(21.5, 0.0, 0.0))
	var wire_inside: Vector3 = garrison_chunk.to_global(Vector3(14.5, 0.0, 0.0))
	var breach_path: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, wire_outside, wire_inside, true)
	var breach_len: float = 0.0
	for k: int in range(breach_path.size() - 1):
		breach_len += breach_path[k].distance_to(breach_path[k + 1])
	if breach_path.size() < 2 or breach_path[breach_path.size() - 1].distance_to(wire_inside) > 1.0 or breach_len > 10.0:
		_fail("Expected direct path through opened perimeter wire breach (len=" + str(breach_len) + ")")
		return

	raid.queue_free()
	await process_frame
	print("GARRISON_HEADLESS_OK")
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
            proc.ExitCode = 0 && stdout.Contains("GARRISON_HEADLESS_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)
