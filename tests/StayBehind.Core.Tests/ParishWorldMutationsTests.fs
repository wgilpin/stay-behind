module StayBehind.Core.Tests.ParishWorldMutationsTests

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

[<Fact>]
let ``OperationSessionCoordinator_exposes_ActiveFloodlightPois_and_IsDieselLouvresOpen_without_BoxMesh_and_under_400_lines`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let parishAsmPath = Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.cs")
    let mutationsPath = Path.Combine(gameDir, "Scripts", "World", "ParishSceneAssembler.Mutations.cs")
    let sessionParishPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.Parish.cs")

    for path in [ parishAsmPath; mutationsPath; sessionParishPath ] do
        Assert.True(File.Exists(path), $"Expected file at {path}")
        let text = File.ReadAllText(path)
        Assert.DoesNotContain("BoxMesh", text)
        let lines = File.ReadAllLines(path).Length
        Assert.True(lines < 400, $"Expected {Path.GetFileName(path)} < 400 lines, found {lines}")

    withStayBehindAssembly (fun _ asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let parishAsmType = asm.GetType("StayBehind.World.ParishSceneAssembler", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        let coordFloodlightsProp = coordType.GetProperty("ActiveFloodlightPois", publicInstance)
        let coordLouvresProp = coordType.GetProperty("IsDieselLouvresOpen", publicInstance)
        Assert.NotNull(coordFloodlightsProp)
        Assert.NotNull(coordLouvresProp)

        Assert.NotNull(sessionType.GetProperty("ActiveFloodlightPois", publicInstance))
        Assert.NotNull(sessionType.GetProperty("IsDieselLouvresOpen", publicInstance))
        Assert.NotNull(sessionType.GetMethod("GetActiveFloodlightPoisForTest", publicInstance))
        Assert.NotNull(sessionType.GetMethod("IsDieselLouvresOpenForTest", publicInstance))
        Assert.NotNull(sessionType.GetMethod("EquipArmouryThermiteForTest", publicInstance))

        Assert.NotNull(parishAsmType.GetMethod("ApplyParishWorldMutations", publicInstance))

        // Baseline parish operation: empty ActiveFloodlightPois and closed louvres
        let coord = coordType.GetMethod("CreateParishWithSeed", publicStatic).Invoke(null, [| box 101u |])
        let initialFloodlights = coordFloodlightsProp.GetValue(coord) :?> string[]
        let initialLouvres = coordLouvresProp.GetValue(coord) :?> bool
        Assert.Empty(initialFloodlights)
        Assert.False(initialLouvres)

        // Harden farmstead_poi via ResolveRaid on a real Parish map def -> ActiveFloodlightPois contains farmstead_poi
        let currentOpProp = coordType.GetProperty("CurrentOperation", publicInstance)
        let op0 = currentOpProp.GetValue(coord) :?> OperationState
        let obCenter = Vec3.create 0.0f 0.0f 90.0f
        let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
        let feederWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-feeder-power"].WorldNodeId.Value
        let fuelWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-motor-fuel"].WorldNodeId.Value
        let farmSentryId = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
        let mapDef : RaidMapDefinition =
            { SiteId = ParishIds.ParishSectorSiteId
              Bounds = ParishGenerator.ParishBounds
              BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
              SquadSpawns =
                [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
                  { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 90.0f } ]
              BivouacPatrolSpawns =
                [ { Id = farmSentryId; SpawnPosition = Vec3.create -30.0f 0.0f 0.0f; Waypoints = [ Vec3.create -30.0f 0.0f 0.0f ] } ]
              SweepPatrolSpawns = []
              ReinforcementSpawns = []
              CampfirePosition = None
              QrfEntryAnchors = [ garrisonAnchor ]
              GarrisonQrfAnchor = Some garrisonAnchor
              RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
              LootAnchors = Map.empty
              CommsRelayAnchor = None
              TacticalFixtures =
                Map.ofList
                    [ feederWorldId,
                      { Id = feederWorldId
                        Kind = TacticalFixtureKind.InteriorThermiteTarget
                        Position = Vec3.create 30.0f 0.0f 0.0f
                        Label = "Feeder Switchgear"
                        State = TacticalFixtureState.Intact }
                      fuelWorldId,
                      { Id = fuelWorldId
                        Kind = TacticalFixtureKind.InteriorThermiteTarget
                        Position = Vec3.create -25.0f 0.0f 5.0f
                        Label = "Aux Fuel"
                        State = TacticalFixtureState.Intact } ] }

        let raid1 = Operation.beginRaidWithMap op0 mapDef
        let living = raid1.Soldiers |> Map.toList |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)
        let finishedRaid1 =
            { raid1 with
                HasSortieActivity = true
                Patrol = Map.change farmSentryId (Option.map (fun m -> { m with Hp = 0 })) raid1.Patrol
                Outcome = Victory(living, []) }
        let resolveMethod = coordType.GetMethod("ResolveRaid", publicInstance)
        resolveMethod.Invoke(coord, [| box finishedRaid1 |]) |> ignore

        let hardenedFloodlights = coordFloodlightsProp.GetValue(coord) :?> string[]
        Assert.Contains(ParishIds.FarmsteadPoiInstanceId, hardenedFloodlights)
        Assert.False(coordLouvresProp.GetValue(coord) :?> bool)

        // Sabotage sys-feeder-power and sys-motor-fuel -> ActiveFloodlightPois darkens and IsDieselLouvresOpen becomes true
        let op1 = currentOpProp.GetValue(coord) :?> OperationState
        let raid2 = Operation.beginRaidWithMap op1 mapDef
        let wrecked =
            raid2.TacticalFixtures
            |> Map.change feederWorldId (Option.map (fun f -> { f with State = TacticalFixtureState.DestroyedSilent }))
            |> Map.change fuelWorldId (Option.map (fun f -> { f with State = TacticalFixtureState.DestroyedSilent }))
        let finishedRaid2 =
            { raid2 with
                HasSortieActivity = true
                TacticalFixtures = wrecked
                Outcome = Victory(living, []) }
        resolveMethod.Invoke(coord, [| box finishedRaid2 |]) |> ignore

        Assert.Empty(coordFloodlightsProp.GetValue(coord) :?> string[])
        Assert.True(coordLouvresProp.GetValue(coord) :?> bool))

[<Fact>]
let ``Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let godotBin = "/Applications/Godot_mono.app/Contents/MacOS/Godot"
    Assert.True(File.Exists(godotBin), $"Expected Godot binary at {godotBin}")

    let scriptPath = Path.Combine(Path.GetTempPath(), $"verify_parish_world_mutations_{Guid.NewGuid():N}.gd")
    let gdScript =
        """extends SceneTree

func _fail(msg: String) -> void:
	printerr("PARISH_MUTATIONS_FAIL: " + msg)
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

func _initialize() -> void:
	call_deferred("_run_checks")

func _run_checks() -> void:
	var session: Node = get_root().get_node_or_null("OperationSession")
	if session == null:
		_fail("Missing /root/OperationSession autoload")
		return

	for req_method: String in [
		"StartParishOperationForTest",
		"QueueParishRaidForTest",
		"GetActiveFloodlightPoisForTest",
		"IsDieselLouvresOpenForTest",
		"GetSabotageGraphStateForTest",
		"EquipArmouryThermiteForTest"
	]:
		if not session.has_method(req_method):
			_fail("OperationSession missing helper method: " + req_method)
			return

	if not bool(session.call("StartParishOperationForTest", 101)):
		_fail("StartParishOperationForTest(101) returned false")
		return

	var initial_floodlights: Array = session.call("GetActiveFloodlightPoisForTest") as Array
	if initial_floodlights.size() != 0:
		_fail("Expected empty initial ActiveFloodlightPois, got " + str(initial_floodlights))
		return
	if bool(session.call("IsDieselLouvresOpenForTest")):
		_fail("Expected initial IsDieselLouvresOpen == false")
		return

	var raid_packed: PackedScene = ResourceLoader.load("res://Scenes/Maps/RaidHost.tscn") as PackedScene
	if raid_packed == null:
		_fail("Failed to load RaidHost.tscn")
		return

	var nav_map: RID = get_root().get_world_3d().get_navigation_map()

	# -------------------------------------------------------------------------
	# Sortie 1: Baseline unhardened + louvres sealed; harden farmstead_poi
	# -------------------------------------------------------------------------
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed for Sortie 1")
		return

	var pre_iter0: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid0: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid0)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter0):
		_fail("Sortie 1 navmesh did not bake")
		return

	var nav0: NavigationRegion3D = raid0.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var sim0: Node = raid0.get_node_or_null("SimulationHost")
	var asm0: Node = raid0.get_node_or_null("ParishSceneAssembler")
	if nav0 == null or sim0 == null or asm0 == null:
		_fail("Sortie 1 RaidHost missing NavigationRegion3D, SimulationHost, or ParishSceneAssembler")
		return

	if nav0.get_node_or_null("ParishFloodlights") != null:
		_fail("Expected zero ParishFloodlights on unhardened Night 1")
		return

	var louvre0: Node3D = nav0.get_node_or_null("russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack/HeadworksExhaustLouvre") as Node3D
	if louvre0 == null:
		_fail("Missing HeadworksExhaustLouvre under GarrisonHqDumpStack on Sortie 1")
		return
	if not louvre0.has_meta("diesel_louvres_open") or bool(louvre0.get_meta("diesel_louvres_open")):
		_fail("Expected metadata/diesel_louvres_open == false on Sortie 1")
		return
	if not louvre0.rotation_degrees.is_equal_approx(Vector3.ZERO):
		_fail("Expected sealed HeadworksExhaustLouvre rotation_degrees == (0,0,0), got " + str(louvre0.rotation_degrees))
		return
	var sealed_transform: Transform3D = louvre0.transform
	if not _assert_no_box_mesh_recursive(louvre0, "Sortie1 HeadworksExhaustLouvre"):
		return

	var sum0: Dictionary = asm0.call("GetAssembledSummaryForTest") as Dictionary
	var base_spawn: Vector3 = sum0.get("base_spawn", Vector3.ZERO) as Vector3
	var farm_origin: Vector3 = sum0.get("farmstead_origin", Vector3.ZERO) as Vector3

	sim0.call("FinishHatchAndStepForTest", 0.05)
	sim0.call("StagePatrolMemberForTest", "farmstead_poi:patrol-1", farm_origin)
	sim0.call("StageOperatorForCombatTest", "soldier-1", farm_origin + Vector3(0.0, 0.0, 7.0))
	sim0.call("EnqueueThrowGrenadeCommand", "soldier-1", farm_origin)
	sim0.call("FinishHatchAndStepForTest", 4.5)

	_stage_all_soldiers_at(sim0, base_spawn)
	sim0.call("EnqueueExtractAllForTest")
	sim0.call("FinishHatchAndStepForTest", 0.5)
	if int(sim0.get("MissionOutcome")) != 1:
		_fail("Expected Sortie 1 extraction Victory (1), got " + str(sim0.get("MissionOutcome")))
		return
	if not bool(sim0.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Sortie 1")
		return

	raid0.queue_free()
	await process_frame
	await process_frame

	var hardened_floodlights: Array = session.call("GetActiveFloodlightPoisForTest") as Array
	if not hardened_floodlights.has("farmstead_poi"):
		_fail("Expected farmstead_poi in ActiveFloodlightPois after Sortie 1 incident, got " + str(hardened_floodlights))
		return

	# -------------------------------------------------------------------------
	# Sortie 2 (AC-1): Hardened farmstead_poi spawns procedural floodlight mast + SpotLight3D
	# Then sabotage sys-feeder-power + sys-motor-fuel to derive FeederPowerCut + DieselLouvresOpen
	# -------------------------------------------------------------------------
	if not bool(session.call("EquipArmouryThermiteForTest", "soldier-1")):
		_fail("Failed to equip spare thermite onto soldier-1 before Sortie 2")
		return
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed for Sortie 2")
		return

	var pre_iter1: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid1: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid1)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter1):
		_fail("Sortie 2 navmesh did not bake")
		return

	var nav1: NavigationRegion3D = raid1.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var sim1: Node = raid1.get_node_or_null("SimulationHost")
	var floodlights_root: Node = nav1.get_node_or_null("ParishFloodlights")
	if floodlights_root == null:
		_fail("Expected ParishFloodlights node on Sortie 2 for hardened farmstead_poi")
		return
	var farm_floodlight: Node3D = floodlights_root.get_node_or_null("Floodlight_farmstead_poi") as Node3D
	if farm_floodlight == null:
		_fail("Expected Floodlight_farmstead_poi under ParishFloodlights")
		return
	var pole_mesh: MeshInstance3D = farm_floodlight.get_node_or_null("FloodlightPole") as MeshInstance3D
	if pole_mesh == null or not (pole_mesh.mesh is CylinderMesh):
		_fail("Expected FloodlightPole with CylinderMesh under Floodlight_farmstead_poi")
		return
	var spot1: SpotLight3D = farm_floodlight.get_node_or_null("FloodlightSpot") as SpotLight3D
	if spot1 == null or not spot1.visible or spot1.light_energy <= 0.0:
		_fail("Expected active SpotLight3D under Floodlight_farmstead_poi")
		return
	if not _assert_no_box_mesh_recursive(floodlights_root, "Sortie2 ParishFloodlights"):
		return

	var louvre1: Node3D = nav1.get_node_or_null("russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack/HeadworksExhaustLouvre") as Node3D
	if louvre1 == null or bool(louvre1.get_meta("diesel_louvres_open")):
		_fail("Expected sealed HeadworksExhaustLouvre on Sortie 2 before systemic sabotage")
		return

	var graph1: Dictionary = session.call("GetSabotageGraphStateForTest") as Dictionary
	var feeder_id: String = String(graph1.get("feeder_power_world_id", ""))
	var motor_id: String = String(graph1.get("motor_fuel_world_id", ""))
	if feeder_id == "" or motor_id == "":
		_fail("Missing feeder_power_world_id or motor_fuel_world_id in GetSabotageGraphStateForTest: " + str(graph1))
		return

	var feeder_pos: Vector3 = sim1.call("GetTacticalFixturePosition", feeder_id) as Vector3
	var motor_pos: Vector3 = sim1.call("GetTacticalFixturePosition", motor_id) as Vector3
	if feeder_pos.is_equal_approx(Vector3.ZERO) or motor_pos.is_equal_approx(Vector3.ZERO):
		_fail("Missing fixture world position for " + feeder_id + " or " + motor_id)
		return

	sim1.call("FinishHatchAndStepForTest", 0.05)
	sim1.call("StageOperatorForCombatTest", "soldier-3", feeder_pos + Vector3(0.0, 0.0, 1.5))
	sim1.call("StageOperatorForCombatTest", "soldier-1", motor_pos + Vector3(0.0, 0.0, 1.5))
	sim1.call("EnqueueUseKitItemAtForTest", "soldier-3", "thermite", feeder_pos)
	sim1.call("EnqueueUseKitItemAtForTest", "soldier-1", "thermite", motor_pos)
	sim1.call("FinishHatchAndStepForTest", 9.5)

	_stage_all_soldiers_at(sim1, base_spawn)
	sim1.call("EnqueueExtractAllForTest")
	sim1.call("FinishHatchAndStepForTest", 0.5)
	if int(sim1.get("MissionOutcome")) != 1:
		_fail("Expected Sortie 2 extraction Victory (1), got " + str(sim1.get("MissionOutcome")))
		return
	if not bool(sim1.call("CompleteCampaignRaid")):
		_fail("CompleteCampaignRaid failed on Sortie 2")
		return

	raid1.queue_free()
	await process_frame
	await process_frame

	var dark_floodlights: Array = session.call("GetActiveFloodlightPoisForTest") as Array
	if dark_floodlights.size() != 0:
		_fail("Expected empty ActiveFloodlightPois after FeederPowerCut, got " + str(dark_floodlights))
		return
	if not bool(session.call("IsDieselLouvresOpenForTest")):
		_fail("Expected IsDieselLouvresOpen == true after systemic sabotage")
		return

	# -------------------------------------------------------------------------
	# Sortie 3 (AC-2 & AC-3): Floodlights darkened + Headworks louvres rotated open (35 deg)
	# -------------------------------------------------------------------------
	if not bool(session.call("QueueParishRaidForTest")):
		_fail("QueueParishRaidForTest failed for Sortie 3")
		return

	var pre_iter2: int = NavigationServer3D.map_get_iteration_id(nav_map)
	var raid2: Node3D = raid_packed.instantiate() as Node3D
	get_root().add_child(raid2)
	await process_frame
	await process_frame
	if not await _wait_nav_advance(nav_map, pre_iter2):
		_fail("Sortie 3 navmesh did not bake")
		return

	var nav2: NavigationRegion3D = raid2.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	var floodlights_after_cut: Node = nav2.get_node_or_null("ParishFloodlights")
	if floodlights_after_cut != null:
		_fail("Expected no ParishFloodlights after FeederPowerCut")
		return

	var louvre2: Node3D = nav2.get_node_or_null("russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack/HeadworksExhaustLouvre") as Node3D
	if louvre2 == null:
		_fail("Missing HeadworksExhaustLouvre on Sortie 3")
		return
	if not louvre2.has_meta("diesel_louvres_open") or not bool(louvre2.get_meta("diesel_louvres_open")):
		_fail("Expected metadata/diesel_louvres_open == true on Sortie 3")
		return
	if louvre2.transform.is_equal_approx(sealed_transform):
		_fail("Expected distinct open transform on HeadworksExhaustLouvre vs sealed Sortie 1")
		return
	if absf(louvre2.rotation_degrees.x - 35.0) > 0.1:
		_fail("Expected HeadworksExhaustLouvre rotation_degrees.x == 35.0 when open, got " + str(louvre2.rotation_degrees))
		return
	var slat0: Node3D = louvre2.get_node_or_null("LouvreSlat0") as Node3D
	if slat0 == null or absf(slat0.rotation_degrees.x - 35.0) > 0.1:
		_fail("Expected LouvreSlat0 open tilt 35.0 deg")
		return
	if not _assert_no_box_mesh_recursive(louvre2, "Sortie3 HeadworksExhaustLouvre"):
		return

	raid2.queue_free()
	await process_frame
	print("PARISH_WORLD_MUTATIONS_OK")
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
            proc.ExitCode = 0 && stdout.Contains("PARISH_WORLD_MUTATIONS_OK", StringComparison.Ordinal),
            $"Godot headless verification failed (exit {proc.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}")
    finally
        if File.Exists(scriptPath) then
            File.Delete(scriptPath)

