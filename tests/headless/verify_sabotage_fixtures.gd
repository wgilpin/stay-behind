extends SceneTree
## Batched headless check for the Phase 04 sabotage fixture anchors (epic 05, AC-4).
## Run (outside the sandbox):
##   HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless \
##     --path src/StayBehind --script <abs path>/verify_sabotage_fixtures.gd

const RELAY_SCENE: String = "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn"
const FARM_SCENE: String = "res://Scenes/Chunks/FarmsteadPoiChunk.tscn"

# AnchorId -> expected ChunkAnchorKind value (14 = ExteriorPe8Target, 15 = InteriorThermiteTarget).
const RELAY_EXPECTED: Dictionary = {
	"relay-mast-pe8": 14,
	"relay-rack-thermite": 15,
	"relay-generator": 15,
}
const FARM_EXPECTED: Dictionary = {
	"farm-vehicle": 15,
}

var _failures: Array[String] = []
var _scenes: Array[Node] = []


func _initialize() -> void:
	for path: String in [RELAY_SCENE, FARM_SCENE]:
		var packed: PackedScene = load(path) as PackedScene
		if packed == null:
			_failures.append("%s did not load as a PackedScene" % path)
			continue
		var inst: Node = packed.instantiate()
		if inst == null:
			_failures.append("%s did not instantiate" % path)
			continue
		get_root().add_child(inst)
		_scenes.append(inst)
	# Defer assertions so C# _Ready() / script binding has run for the attached scenes.
	call_deferred("_verify")


func _verify() -> void:
	if _scenes.size() == 2:
		_check_scene(_scenes[0], RELAY_EXPECTED, RELAY_SCENE)
		_check_scene(_scenes[1], FARM_EXPECTED, FARM_SCENE)
		_check_rack_behind_door(_scenes[0])
	if _failures.is_empty():
		print("verify_sabotage_fixtures: PASS (2 scenes, %d fixtures)" % (RELAY_EXPECTED.size() + FARM_EXPECTED.size()))
		quit(0)
	else:
		for f: String in _failures:
			printerr("verify_sabotage_fixtures: FAIL - %s" % f)
		quit(1)


func _check_scene(root: Node, expected: Dictionary, label: String) -> void:
	var found: Dictionary = {}
	var anchors: Node = root.get_node_or_null("Anchors")
	if anchors == null:
		_failures.append("%s has no Anchors node" % label)
		return
	for child: Node in anchors.get_children():
		var anchor_id: Variant = child.get("AnchorId")
		if anchor_id == null:
			continue
		var id: String = str(anchor_id)
		if expected.has(id):
			var kind: Variant = child.get("Kind")
			if kind == null:
				_failures.append("%s: anchor %s has no Kind (C# script not bound)" % [label, id])
			elif int(kind) != int(expected[id]):
				_failures.append("%s: anchor %s Kind=%s expected %s" % [label, id, str(kind), str(expected[id])])
			found[id] = child
	for id: String in expected.keys():
		if not found.has(id):
			_failures.append("%s: fixture anchor %s did not resolve" % [label, id])
	var box_meshes: int = _count_box_meshes(root)
	if box_meshes > 0:
		_failures.append("%s: %d BoxMesh instance(s) present" % [label, box_meshes])


func _count_box_meshes(node: Node) -> int:
	var count: int = 0
	if node is MeshInstance3D:
		var mesh_inst: MeshInstance3D = node as MeshInstance3D
		if mesh_inst.mesh is BoxMesh:
			count += 1
	for child: Node in node.get_children():
		count += _count_box_meshes(child)
	return count


func _check_rack_behind_door(relay: Node) -> void:
	var rack: Node3D = relay.get_node_or_null("Anchors/RackThermiteAnchor") as Node3D
	var door: Node3D = relay.get_node_or_null("BackroomLockedDoorObstacle") as Node3D
	if rack == null or door == null:
		_failures.append("relay: rack anchor or backroom door obstacle missing")
		return
	if not door.has_meta("breach_node_id") or str(door.get_meta("breach_node_id")) != "breach-relay-backroom-door":
		_failures.append("relay: backroom door lost its breach_node_id metadata")
	# Rack must sit inside the backroom (pharmacy at (-10.5, 3); room x -14.1..-10.7, z -1.8..2.2).
	var p: Vector3 = rack.global_position
	if p.x < -14.1 or p.x > -10.7 or p.z < -1.8 or p.z > 2.2:
		_failures.append("relay: rack at %s is outside the backroom" % str(p))
