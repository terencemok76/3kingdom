extends SceneTree

# --audio-driver Dummy --fixed-fps 10 --script res://tests/RiverFlowPreview.gd
const WINDOWS := [Vector2i(485, 145), Vector2i(784, 247),
	Vector2i(495, 510), Vector2i(907, 456)]
const SIZE := Vector2i(220, 112)
const DIR := "res://tmpbuild/se4b"

func _initialize():
	run.call_deferred()

func run():
	var scene := preload("res://scenes/map/MapScene.tscn").instantiate()
	var material: ShaderMaterial = scene.get_node("WorldRoot/BackgroundSprite").material
	scene.free()
	var view := SubViewport.new()
	view.size = Vector2i(2508, 1254)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	for i in 2:
		var layer := Sprite2D.new()
		layer.centered = false
		layer.texture = preload("res://assets/map/china_map_v3.png")
		layer.position.x = i * 1254
		layer.material = material.duplicate()
		layer.material.set_shader_parameter("season_weights", Vector4(0, 1, 0, 0))
		if i == 1:
			var blank := Image.create_empty(1, 1, false, Image.FORMAT_RGBA8)
			layer.material.set_shader_parameter("river_flow", ImageTexture.create_from_image(blank))
		view.add_child(layer)
	var film := Image.create_empty(2200, 3584, false, Image.FORMAT_RGB8)
	for k in 80:
		await RenderingServer.frame_post_draw
		var image := view.get_texture().get_image()
		image.convert(Image.FORMAT_RGB8)
		if k == 10:
			for point in WINDOWS + [Vector2i(989, 696), Vector2i(570, 955), Vector2i(680, 622)]:
				var same := image.get_region(Rect2i(point, SIZE)).get_data() == image.get_region(Rect2i(point + Vector2i(1254, 0), SIZE)).get_data()
				if same == WINDOWS.has(point):
					push_error("River mask mismatch at %s" % point)
					quit(1)
					return
		for i in WINDOWS.size():
			var pos := Vector2i(k % 10 * SIZE.x, (k / 10 * 4 + i) * SIZE.y)
			film.blit_rect(image, Rect2i(WINDOWS[i], SIZE), pos)
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(DIR))
	var err := film.save_webp(DIR + "/rivers.webp", true)
	print("SE4B river and control windows checked. WebP status ", err)
	var routes := preload("res://tools/BakeRiverFlow.gd")
	for i in WINDOWS.size():
		if not follows_channel(film, i, routes.YELLOW if i < 2 else routes.YANGTZE):
			quit(1)
			return
	quit(err)

# Compare brightness changes one second apart, cancelling the static ink.
# At 3 px/s the downstream sample should repeat the upstream signal.
func follows_channel(film: Image, index: int, points: Array) -> bool:
	var path := Curve2D.new()
	path.bake_interval = .5
	for i in range(0, points.size(), 2):
		path.add_point(Vector2(points[i], points[i+1]))
	var score := Vector2.ZERO
	var region := Rect2i(WINDOWS[index], SIZE)
	var second := Vector2i(0, SIZE.y * 4)
	for d in range(0, int(path.get_baked_length()) - 3, 2):
		var p := Vector2i(path.sample_baked(d).round())
		var q := Vector2i(path.sample_baked(d + 3).round())
		if not region.has_point(p) or not region.has_point(q):
			continue
		for k in range(0, 60, 2):
			var origin := Vector2i(k % 10 * SIZE.x, (k / 10 * 4 + index) * SIZE.y) - region.position
			var u := p + origin
			var v := q + origin
			var u0 := film.get_pixelv(u).g - film.get_pixelv(u + second).g
			var v0 := film.get_pixelv(v).g - film.get_pixelv(v + second).g
			var u1 := film.get_pixelv(u + second).g - film.get_pixelv(u + second * 2).g
			var v1 := film.get_pixelv(v + second).g - film.get_pixelv(v + second * 2).g
			score += Vector2(u0 * v1, v0 * u1)
	print("SE4B window ", index, " downstream vs upstream ", score)
	return score.x > maxf(0.0, score.y)
