module StayBehind.Core.Tests.ScavengeCottageSceneTests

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

let private getDoorGapFromPiers (origins: Map<string, Vec3>) (subs: Map<string, string * string>) (pierA: TscnNode) (pierB: TscnNode) =
    let centerA = nodeLocalCenter origins pierA
    let centerB = nodeLocalCenter origins pierB
    let sizeA = parseBoxShapeSize subs pierA.Body |> Option.get
    let sizeB = parseBoxShapeSize subs pierB.Body |> Option.get
    let leftPier, leftSize, rightPier, rightSize =
        if centerA.X < centerB.X then centerA, sizeA, centerB, sizeB
        else centerB, sizeB, centerA, sizeA
    (rightPier.X - rightSize.X * 0.5f) - (leftPier.X + leftSize.X * 0.5f)

[<Fact>]
let ``ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let cottagePath = Path.Combine(gameDir, "Scenes", "Chunks", "ScavengeCottageChunk.tscn")
    let farmPath = Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn")
    let relayPath = Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn")
    let raidHostPath = Path.Combine(gameDir, "Scenes", "Maps", "RaidHost.tscn")
    let parishAsmPath = Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.cs")

    Assert.True(File.Exists(cottagePath), $"Expected ScavengeCottageChunk.tscn at {cottagePath}")

    let cottageText = File.ReadAllText(cottagePath)
    let farmText = File.ReadAllText(farmPath)
    let relayText = File.ReadAllText(relayPath)
    let raidHostText = File.ReadAllText(raidHostPath)
    let parishAsmText = File.ReadAllText(parishAsmPath)

    // AC-1: Zero BoxMesh across ScavengeCottageChunk, FarmsteadPoiChunk, RoadsideRelayPoiChunk, RaidHost, ParishSceneAssembler
    for (label, text) in [ "ScavengeCottageChunk.tscn", cottageText
                           "FarmsteadPoiChunk.tscn", farmText
                           "RoadsideRelayPoiChunk.tscn", relayText
                           "RaidHost.tscn", raidHostText
                           "ParishSceneAssembler.cs", parishAsmText ] do
        Assert.DoesNotContain("BoxMesh", text)

    // ScavengeCottageChunk metadata & 20m x 20m [-10..10] bounds
    let cottageNodes = parseTscnNodes cottageText
    let cottageSubs = parseSubResourceBlocks cottageText
    let cottageOrigins = buildParentOrigins cottageNodes
    let cottageRoot = cottageNodes |> List.head

    Assert.True(hasMetaValue cottageRoot.Body "chunk_id" "scavenge_cottage_poi", "ScavengeCottageChunk root must declare metadata/chunk_id = \"scavenge_cottage_poi\"")
    Assert.Contains("metadata/bounds_min = Vector2(-10, -10)", cottageRoot.Body)
    Assert.Contains("metadata/bounds_max = Vector2(10, 10)", cottageRoot.Body)

    // BuildingOcclusionController / RoofCutawayController compatibility
    Assert.Contains("RoofCutawayController.cs", cottageText)
    Assert.True(cottageNodes |> List.exists (fun n -> n.Name = "RoofVisual"), "Expected RoofVisual node in ScavengeCottageChunk.tscn")
    Assert.True(cottageNodes |> List.exists (fun n -> n.Name = "WallsBody"), "Expected WallsBody node in ScavengeCottageChunk.tscn")

    // Front & back doorway clearances >= 2.35m high x >= 1.4m wide
    let frontPierW = cottageNodes |> List.find (fun n -> n.Name = "FrontWallWest")
    let frontPierE = cottageNodes |> List.find (fun n -> n.Name = "FrontWallEast")
    let frontLintel = cottageNodes |> List.find (fun n -> n.Name = "FrontDoorLintel")
    let frontGap = getDoorGapFromPiers cottageOrigins cottageSubs frontPierW frontPierE
    let frontLintelCenter = nodeLocalCenter cottageOrigins frontLintel
    let frontLintelSize = parseBoxShapeSize cottageSubs frontLintel.Body |> Option.get
    let frontClearHeight = frontLintelCenter.Y - frontLintelSize.Y * 0.5f
    Assert.True(frontGap >= 1.4f, $"Front doorway width {frontGap:F2}m < 1.4m")
    Assert.True(frontClearHeight >= 2.35f, $"Front doorway lintel bottom {frontClearHeight:F2}m < 2.35m")

    let backPierW = cottageNodes |> List.find (fun n -> n.Name = "BackWallWest")
    let backPierE = cottageNodes |> List.find (fun n -> n.Name = "BackWallEast")
    let backLintel = cottageNodes |> List.find (fun n -> n.Name = "BackDoorLintel")
    let backGap = getDoorGapFromPiers cottageOrigins cottageSubs backPierW backPierE
    let backLintelCenter = nodeLocalCenter cottageOrigins backLintel
    let backLintelSize = parseBoxShapeSize cottageSubs backLintel.Body |> Option.get
    let backClearHeight = backLintelCenter.Y - backLintelSize.Y * 0.5f
    Assert.True(backGap >= 1.4f, $"Back doorway width {backGap:F2}m < 1.4m")
    Assert.True(backClearHeight >= 2.35f, $"Back doorway lintel bottom {backClearHeight:F2}m < 2.35m")

    // 1 LockedDoorBreach ChunkAnchorNode (Kind = 13) + matching metadata/breach_node_id obstacle
    let doorBreachAnchors =
        cottageNodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 13)
    Assert.Single(doorBreachAnchors) |> ignore
    let breachId = tryGetStringProp doorBreachAnchors.Head.Body "AnchorId" |> Option.defaultValue ""
    Assert.False(String.IsNullOrWhiteSpace(breachId))
    Assert.True(
        cottageNodes |> List.exists (fun n -> n.NodeType = "StaticBody3D" && hasMetaValue n.Body "breach_node_id" breachId),
        $"Expected StaticBody3D obstacle with metadata/breach_node_id = \"{breachId}\"")

    // >= 2 LootAnchor nodes (Kind = 9) matching ParishGenerator loot-pantry & loot-study inside [-10..10]
    let lootAnchors =
        cottageNodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 9)
    Assert.True(lootAnchors.Length >= 2, $"Expected >= 2 LootAnchor nodes, found {lootAnchors.Length}")
    let lootIds = lootAnchors |> List.choose (fun n -> tryGetStringProp n.Body "AnchorId")
    Assert.Contains("loot-pantry", lootIds)
    Assert.Contains("loot-study", lootIds)
    for lootNode in lootAnchors do
        let p = nodeLocalCenter cottageOrigins lootNode
        Assert.InRange(p.X, -9.5f, 9.5f)
        Assert.InRange(p.Z, -9.5f, 9.5f)

    // FarmsteadPoiChunk & RoadsideRelayPoiChunk tag Russian wire/vehicle/generator props with metadata/occupation_id
    let farmNodes = parseTscnNodes farmText
    let relayNodes = parseTscnNodes relayText
    let farmOccNodes = farmNodes |> List.filter (fun n -> hasAnyMetaKey n.Body "occupation_id")
    let relayOccNodes = relayNodes |> List.filter (fun n -> hasAnyMetaKey n.Body "occupation_id")
    Assert.True(farmOccNodes.Length >= 2, $"Expected FarmsteadPoiChunk to tag wire + patrol vehicle with metadata/occupation_id (found {farmOccNodes.Length})")
    Assert.True(relayOccNodes.Length >= 2, $"Expected RoadsideRelayPoiChunk to tag wire + generator props with metadata/occupation_id (found {relayOccNodes.Length})")
    Assert.True(farmOccNodes |> List.exists (fun n -> n.Name.Contains("Wire", StringComparison.OrdinalIgnoreCase)), "Expected Farmstead wire obstacle tagged with occupation_id")
    Assert.True(farmOccNodes |> List.exists (fun n -> n.Name.Contains("Vehicle", StringComparison.OrdinalIgnoreCase)), "Expected Farmstead patrol vehicle tagged with occupation_id")
    Assert.True(relayOccNodes |> List.exists (fun n -> n.Name.Contains("Wire", StringComparison.OrdinalIgnoreCase)), "Expected RoadsideRelay wire obstacle tagged with occupation_id")
    Assert.True(relayOccNodes |> List.exists (fun n -> n.Name.Contains("Generator", StringComparison.OrdinalIgnoreCase)), "Expected RoadsideRelay generator tagged with occupation_id")

    // AC-2: RaidHost.tscn attaches OccupationVisibilityController outside NavigationRegion3D
    let raidHostNodes = parseTscnNodes raidHostText
    let occControllerNode = raidHostNodes |> List.tryFind (fun n -> n.Name = "OccupationVisibilityController")
    Assert.True(occControllerNode.IsSome, "Expected OccupationVisibilityController node in RaidHost.tscn")
    Assert.Equal(".", occControllerNode.Value.Parent)
    Assert.Contains("OccupationVisibilityController.cs", raidHostText)

    // AC-2: ParishSceneAssembler registers scavenge_cottage_poi, namespaces occupation_id, and Coordinator exposes OpenBreachIds / DestroyedFixtureIds
    withStayBehindAssembly (fun _ asm ->
        let parishType = asm.GetType("StayBehind.World.ParishSceneAssembler", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        let catalog = parishType.GetMethod("BuildParishChunkSceneCatalog", publicStatic).Invoke(null, Array.empty) :?> IReadOnlyDictionary<string, string>
        Assert.Equal("res://Scenes/Chunks/ScavengeCottageChunk.tscn", catalog.["scavenge_cottage_poi"])

        let prefixOcc = parishType.GetMethod("PrefixOccupationId", publicStatic)
        Assert.NotNull(prefixOcc)
        Assert.Equal("farmstead_poi:occ-farm-wire", prefixOcc.Invoke(null, [| box "farmstead_poi"; box "occ-farm-wire" |]) :?> string)
        Assert.Equal("farmstead_poi:occ-farm-wire", prefixOcc.Invoke(null, [| box "farmstead_poi"; box "farmstead_poi:occ-farm-wire" |]) :?> string)

        Assert.NotNull(coordType.GetProperty("OpenBreachIds", publicInstance))
        Assert.NotNull(coordType.GetProperty("DestroyedFixtureIds", publicInstance)))

[<Fact>]
let ``Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_scavenge_cottage_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

func _fail(msg: String) -> void:
	printerr("COTTAGE_HEADLESS_FAIL: " + msg)
	quit(1)

func _find_node_by_meta(root_node: Node, meta_key: String, target_val: String) -> Node3D:
	if root_node is Node3D and root_node.has_meta(meta_key) and String(root_node.get_meta(meta_key)) == target_val:
		return root_node as Node3D
	for child: Node in root_node.get_children():
		var found: Node3D = _find_node_by_meta(child, meta_key, target_val)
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

func _initialize() -> void:
	call_deferred("_run_checks")

func _run_checks() -> void:
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	if not bool(session.call("StartParishSeededRaidForTest", 19)):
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

	var nav_region: NavigationRegion3D = raid1.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	if nav_region == null:
		_fail("Missing NavigationRegion3D")
		return

	var cur_iter: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var wait_frames: int = 0
	while cur_iter <= pre_iter and wait_frames < 120:
		await physics_frame
		cur_iter = NavigationServer3D.map_get_iteration_id(nav_map)
		wait_frames += 1
	if cur_iter <= pre_iter:
		_fail("NavigationServer3D.map_get_iteration_id did not advance (" + str(pre_iter) + " -> " + str(cur_iter) + ")")
		return

	# AC-3: 2-3 scavenge_cottage_0N instances exist
	var cottage_count: int = 0
	var cottage1: Node3D = null
	for i: int in range(1, 4):
		var c_name: String = "scavenge_cottage_0" + str(i)
		var c_node: Node3D = nav_region.get_node_or_null(c_name) as Node3D
		if c_node != null:
			cottage_count += 1
			if cottage1 == null:
				cottage1 = c_node
	if cottage_count < 2 or cottage_count > 3 or cottage1 == null:
		_fail("Expected 2-3 scavenge_cottage_0N instances, got " + str(cottage_count))
		return

	# AC-2: OccupationVisibilityController attached outside NavigationRegion3D with registered props
	var occ_ctrl: Node = raid1.get_node_or_null("OccupationVisibilityController")
	if occ_ctrl == null:
		_fail("Missing OccupationVisibilityController outside NavigationRegion3D")
		return
	if int(occ_ctrl.get("RegisteredPropCount")) <= 0:
		_fail("Expected OccupationVisibilityController.RegisteredPropCount > 0")
		return

	# AC-3: FogOfWarRenderer.GetExploredAt is 1.0 across distant cells on frame 0
	var fog: Node = raid1.get_node_or_null("FogOfWarRenderer")
	if fog == null:
		_fail("Missing FogOfWarRenderer")
		return
	for pt: Vector2 in [Vector2(-70.0, -90.0), Vector2(60.0, -50.0), Vector2(0.0, 0.0), Vector2(-50.0, 40.0)]:
		var exp_val: float = float(fog.call("GetExploredAt", pt.x, pt.y))
		if absf(exp_val - 1.0) > 0.01:
			_fail("Expected pre-explored fog GetExploredAt == 1.0 at " + str(pt) + ", got " + str(exp_val))
			return

	# AC-3: Walkable navmesh path from outside scavenge_cottage_01 through front doorway into interior room
	var sim_host: Node = raid1.get_node_or_null("SimulationHost")
	var parish_asm: Node = raid1.get_node_or_null("ParishSceneAssembler")
	var summary: Dictionary = parish_asm.call("GetAssembledSummaryForTest") as Dictionary
	var base_spawn: Vector3 = summary.get("base_spawn", Vector3.ZERO) as Vector3
	var pantry_pos: Vector3 = sim_host.call("GetLootNodePosition", "scavenge_cottage_01:loot-pantry") as Vector3
	var study_pos: Vector3 = sim_host.call("GetLootNodePosition", "scavenge_cottage_01:loot-study") as Vector3
	if pantry_pos.is_equal_approx(Vector3.ZERO) or study_pos.is_equal_approx(Vector3.ZERO):
		_fail("Expected scavenge_cottage_01:loot-pantry and loot-study positions in SimulationHost")
		return

	var outside_front: Vector3 = cottage1.to_global(Vector3(0.0, 0.0, 7.5))
	var path_in: PackedVector3Array = NavigationServer3D.map_get_path(nav_map, outside_front, pantry_pos, true)
	if path_in.size() < 2 or path_in[path_in.size() - 1].distance_to(pantry_pos) > 1.5:
		_fail("Navmesh path from cottage front approach to interior pantry failed: size=" + str(path_in.size()) + " end=" + (str(path_in[path_in.size() - 1]) if path_in.size() > 0 else "none") + " target=" + str(pantry_pos))
		return

	# AC-3: Distant occupation_id props start Visible == false while pre-war cottage/farm walls stay Visible == true
	var farm_vehicle: Node3D = _find_node_by_meta(nav_region, "occupation_id", "farmstead_poi:occ-farm-vehicle")
	var farm_wire: Node3D = _find_node_by_meta(nav_region, "occupation_id", "farmstead_poi:occ-farm-wire")
	var relay_gen: Node3D = _find_node_by_meta(nav_region, "occupation_id", "roadside_relay_poi:occ-relay-generator")
	if farm_vehicle == null or farm_wire == null or relay_gen == null:
		_fail("Missing namespaced occupation_id prop nodes under NavigationRegion3D")
		return

	# Ensure frame 0 visibility update runs
	sim_host.call("FinishHatchAndStepForTest", 0.05)
	await process_frame

	if farm_vehicle.visible or farm_wire.visible or relay_gen.visible:
		_fail("Expected distant occupation_id props to start Visible == false")
		return

	var cottage_building: Node3D = cottage1.get_node_or_null("CottageBuilding") as Node3D
	var farm_chunk: Node3D = nav_region.get_node_or_null("farmstead_poi") as Node3D
	var barn_building: Node3D = farm_chunk.get_node_or_null("BarnOutbuilding") as Node3D if farm_chunk != null else null
	if cottage_building == null or not cottage_building.visible or barn_building == null or not barn_building.visible:
		_fail("Expected pre-war CottageBuilding and BarnOutbuilding walls to stay Visible == true in dimmed fog")
		return

	# AC-4: Move observer within live LOS of tagged occupation prop (discovering it)
	var veh_pos: Vector3 = farm_vehicle.global_position
	sim_host.call("StageOperatorForBreachTest", "soldier-1", veh_pos + Vector3(0.0, 0.0, 2.5))
	sim_host.call("FinishHatchAndStepForTest", 0.2)
	await process_frame
	await process_frame
	if not farm_vehicle.visible:
		_fail("Expected farmstead_poi:occ-farm-vehicle to become Visible == true in live LOS")
		return

	# AC-4: Open cottage back-door breach (soldier-3 carries PryBar)
	var cottage_door_id: String = "scavenge_cottage_01:breach-cottage-back-door"
	var outside_back: Vector3 = cottage1.to_global(Vector3(0.0, 0.0, -5.5))
	sim_host.call("StageOperatorForBreachTest", "soldier-3", outside_back)
	sim_host.call("EnqueueInteractCommand", "soldier-3", cottage_door_id)
	sim_host.call("FinishHatchAndStepForTest", 2.5)
	if not bool(sim_host.call("IsTacticalFixtureOpen", cottage_door_id)):
		_fail("Expected scavenge_cottage_01:breach-cottage-back-door to open on Day 1")
		return

	# AC-4: Loot pantry so bergen carries loot, drop bergens in field near cottage, extract
	sim_host.call("StageOperatorForBreachTest", "soldier-1", pantry_pos)
	sim_host.call("EnqueueInteractCommand", "soldier-1", "scavenge_cottage_01:loot-pantry")
	sim_host.call("FinishHatchAndStepForTest", 3.0)

	var stash_drop_pos: Vector3 = outside_front
	sim_host.call("StageOperatorForBreachTest", "soldier-1", stash_drop_pos)
	sim_host.call("EnqueueCacheBergensForTest", "soldier-1")
	sim_host.call("FinishHatchAndStepForTest", 0.25)

	sim_host.call("StageOperatorForBreachTest", "soldier-1", base_spawn)
	sim_host.call("StageOperatorForBreachTest", "soldier-2", base_spawn)
	sim_host.call("StageOperatorForBreachTest", "soldier-3", base_spawn)
	sim_host.call("EnqueueExtractAllForTest")
	sim_host.call("FinishHatchAndStepForTest", 0.5)
	if int(sim_host.get("MissionOutcome")) != 1:
		_fail("Expected Day 1 Victory outcome after extraction, got " + str(sim_host.get("MissionOutcome")))
		return
	if not bool(sim_host.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid returned false on Day 1")
		return
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest returned false for Day 2")
		return

	raid1.queue_free()
	await process_frame
	await process_frame

	# Day 2: re-assemble RaidHost.tscn
	var pre_iter2: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid2: Node3D = packed.instantiate() as Node3D
	get_root().add_child(raid2)
	await process_frame
	await process_frame

	var cur_iter2: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var wait2: int = 0
	while cur_iter2 <= pre_iter2 and wait2 < 120:
		await physics_frame
		cur_iter2 = NavigationServer3D.map_get_iteration_id(nav_map)
		wait2 += 1
	if cur_iter2 <= pre_iter2:
		_fail("Day 2 navmesh iteration did not advance")
		return

	var sim_host2: Node = raid2.get_node_or_null("SimulationHost")
	var nav_region2: NavigationRegion3D = raid2.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var fog2: Node = raid2.get_node_or_null("FogOfWarRenderer")
	sim_host2.call("FinishHatchAndStepForTest", 0.05)
	await process_frame

	# Previously spotted farm_vehicle starts Visible == true in dimmed fog on Day 2 (while distant unspotted relay_gen stays false)
	var farm_vehicle2: Node3D = _find_node_by_meta(nav_region2, "occupation_id", "farmstead_poi:occ-farm-vehicle")
	var relay_gen2: Node3D = _find_node_by_meta(nav_region2, "occupation_id", "roadside_relay_poi:occ-relay-generator")
	if farm_vehicle2 == null or not farm_vehicle2.visible:
		_fail("Expected Day-1 spotted occupation prop farmstead_poi:occ-farm-vehicle to start Visible == true in dimmed fog on Day 2")
		return
	if relay_gen2 == null or relay_gen2.visible:
		_fail("Expected unspotted occupation prop roadside_relay_poi:occ-relay-generator to remain Visible == false on Day 2")
		return
	if float(fog2.call("GetExploredAt", veh_pos.x, veh_pos.z)) < 0.99:
		_fail("Expected dimmed fog GetExploredAt == 1.0 at Day-1 spotted vehicle on Day 2")
		return

	# Day-1 breached cottage door starts open on Day 2 without re-breaching
	if not bool(sim_host2.call("IsTacticalFixtureOpen", cottage_door_id)):
		_fail("Expected scavenge_cottage_01:breach-cottage-back-door to start open in sim on Day 2")
		return
	var door_node2: Node3D = _find_node_by_meta(nav_region2, "breach_node_id", cottage_door_id)
	var door_cs2: CollisionShape3D = _find_first_collision_shape(door_node2) if door_node2 != null else null
	if door_cs2 == null or not door_cs2.disabled:
		_fail("Expected Day-1 breached cottage door collider to start disabled on Day 2")
		return

	# Day-1 dropped FieldStash is present at Day-1 world coordinates on Day 2
	var stash_pos2: Vector3 = sim_host2.call("GetLootNodePosition", "field-stash-d1-1") as Vector3
	var stash_count2: int = int(sim_host2.call("GetLootNodeItemCount", "field-stash-d1-1"))
	if stash_count2 <= 0:
		_fail("Expected field-stash-d1-1 with items on Day 2, got count=" + str(stash_count2))
		return
	if Vector2(stash_pos2.x, stash_pos2.z).distance_to(Vector2(stash_drop_pos.x, stash_drop_pos.z)) > 0.25:
		_fail("FieldStash Day 2 coords mismatch: expected " + str(stash_drop_pos) + ", got " + str(stash_pos2))
		return

	# Move observer near FieldStash on Day 2 and verify LootInteractablePresenter node exists at stash coords
	sim_host2.call("StageOperatorForBreachTest", "soldier-1", stash_pos2 + Vector3(0.0, 0.0, 1.5))
	sim_host2.call("FinishHatchAndStepForTest", 0.15)
	await process_frame
	var loot_pres2: Node = raid2.get_node_or_null("LootInteractablePresenter")
	var stash_node2: Node3D = loot_pres2.get_node_or_null("field-stash-d1-1") as Node3D if loot_pres2 != null else null
	if stash_node2 == null or not stash_node2.visible:
		_fail("Expected LootInteractablePresenter to mount visible field-stash-d1-1 node on Day 2")
		return

	raid2.queue_free()
	await process_frame
	print("COTTAGE_HEADLESS_OK")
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
            proc.ExitCode = 0 && stdout.Contains("COTTAGE_HEADLESS_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)
