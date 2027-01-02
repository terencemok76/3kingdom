extends SceneTree

# Run with --audio-driver Dummy --fixed-fps 2 --script res://tests/MapWeatherCoverage.gd
# Reference sums from the full SE3 brush sets over 120 frames at original speed.
# Sum alpha on transparent terrain so antialiased edges count proportionally.
func _initialize():
	run.call_deferred()

func run():
	var view := SubViewport.new()
	view.size = Vector2i(1254, 1254)
	view.transparent_bg = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var spring := await measure(view, Vector4(1, 0, 0, 0), Rect2i(280, 305, 770, 450))
	var autumn := await measure(view, Vector4(0, 0, 1, 0), Rect2i(420, 202, 640, 530))
	var petals := spring * 100.0 / 20686163
	var leaves := autumn * 100.0 / 23547476
	print("SE3 coverage: petals %.3f%%, leaves %.3f%%" % [petals, leaves])
	quit(0 if absf(petals - 5.0) < 0.25 and absf(leaves - 5.0) < 0.25 else 1)

func measure(view: SubViewport, weights: Vector4, area: Rect2i) -> int:
	var weather = load("res://scripts/map/MapWeather.cs").new()
	view.add_child(weather)
	weather.call("SetSeason", weights)
	var total := 0
	for frame in 120:
		await RenderingServer.frame_post_draw
		var image := view.get_texture().get_image().get_region(area)
		image.convert(Image.FORMAT_RGBA8)
		for pixel in image.get_data().to_int32_array():
			if pixel != 0:
				total += (pixel >> 24) & 255
	weather.queue_free()
	return total
