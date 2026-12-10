extends SceneTree
## Run with an empty temporary Godot project, --script pointing to this file.
var model: Node3D
var camera: Camera3D
var output: String

func _initialize():
	call_deferred("run")

func collect_bounds(node: Node, parent_transform: Transform3D) -> AABB:
	var transform = parent_transform
	if node is Node3D:
		transform = parent_transform * node.transform
	var result = AABB()
	if node is MeshInstance3D:
		result = transform * node.mesh.get_aabb()
	for child in node.get_children():
		var child_box = collect_bounds(child, transform)
		if child_box.size.length() > 0:
			result = child_box if result.size.length() == 0 else result.merge(child_box)
	return result

func run():
	var args = OS.get_cmdline_user_args()
	if args.size() != 2:
		push_error("Expected model GLB and preview output directory")
		quit(1)
		return
	output = args[1]
	DirAccess.make_dir_recursive_absolute(output)
	var document = GLTFDocument.new()
	var state = GLTFState.new()
	var error = document.append_from_file(args[0], state)
	if error != OK:
		push_error("GLB import failed: %s" % error)
		quit(1)
		return
	model = document.generate_scene(state)
	var world = Node3D.new()
	root.add_child(world)
	world.add_child(model)
	var bounds = collect_bounds(model, Transform3D.IDENTITY)
	print("Imported furniture bounds: ", bounds)
	var dimensions = state.json.get("extras", {}).get("dimensions_m", [2.30, .77, .99])
	var expected = Vector3(dimensions[0], dimensions[1], dimensions[2])
	var white_furniture = state.json.get("extras", {}).get("construction", {}).get("white_finish", false) or state.json.get("extras", {}).get("homeform_properties", {}).get("type", "") in ["tvstand", "storage"]
	if (bounds.size - expected).length() > .0001 or abs(bounds.position.y) > .0001:
		push_error("Unexpected dimensions or floor origin")
		quit(1)
		return
	if DisplayServer.get_name() == "headless":
		print("GLB round-trip and dimensions verified")
		quit()
		return
	root.size = Vector2i(1200, 900)
	var environment = WorldEnvironment.new()
	environment.environment = Environment.new()
	environment.environment.background_mode = Environment.BG_COLOR
	environment.environment.background_color = Color("#c9c7c3") if white_furniture else Color("#e9e7e4")
	environment.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.environment.ambient_light_color = Color.WHITE
	environment.environment.ambient_light_energy = .25 if white_furniture else .35
	environment.environment.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	world.add_child(environment)
	var light = DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-50, -35, 0)
	light.light_energy = .4 if white_furniture else .75
	light.shadow_enabled = not white_furniture
	light.directional_shadow_max_distance = 8
	light.shadow_bias = .08
	light.shadow_normal_bias = 1.5
	light.shadow_opacity = .35
	world.add_child(light)
	var fill = DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-35, 130, 0)
	fill.light_energy = .1 if white_furniture else .2
	world.add_child(fill)
	var floor_mesh = MeshInstance3D.new()
	floor_mesh.mesh = BoxMesh.new()
	floor_mesh.mesh.size = Vector3(200, .02, 200)
	floor_mesh.position.y = -.011
	var mat = StandardMaterial3D.new()
	mat.albedo_color = Color("#aaa7a1") if white_furniture else Color("#dbd8d4")
	mat.roughness = 1
	floor_mesh.material_override = mat
	world.add_child(floor_mesh)
	camera = Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = max(bounds.size.x * 1.1, max(bounds.size.y * 1.4, bounds.size.z * 1.3))
	camera.current = true
	world.add_child(camera)
	var views = {"three-quarter": Vector3(3, 1.75, 4), "front": Vector3(0, .95, 5), "side": Vector3(5, .95, .05), "rear": Vector3(-3, 1.6, -4), "top": Vector3(0, 5, 0)}
	for label in views:
		camera.position = views[label]
		camera.look_at(Vector3(0, bounds.size.y / 2, 0), Vector3(0, 0, -1) if label == "top" else Vector3.UP)
		for frame in range(8):
			await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join(label + ".png"))
	print("Saved model previews to ", output)
	quit()
