extends CanvasLayer

# Shared across the main menu, campaign and battle scene changes.
func _ready() -> void:
	if not OS.is_debug_build() or DisplayServer.get_name() == "headless":
		queue_free()
		return

	layer = 1000
	process_mode = Node.PROCESS_MODE_ALWAYS
	var counter := Label.new()
	counter.name = "Counter"
	counter.mouse_filter = Control.MOUSE_FILTER_IGNORE
	counter.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	counter.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	counter.add_theme_font_size_override("font_size", 16)
	counter.add_theme_color_override("font_color", Color("ffe2a2"))
	var background := StyleBoxFlat.new()
	background.bg_color = Color("101916d9")
	background.set_corner_radius_all(4)
	counter.add_theme_stylebox_override("normal", background)
	add_child(counter)
	counter.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	counter.offset_left = -112
	counter.offset_right = -16
	counter.offset_top = 14
	counter.offset_bottom = 42
	counter.text = "FPS  --"

	var timer := Timer.new()
	timer.wait_time = 0.5
	timer.ignore_time_scale = true
	timer.timeout.connect(func():
		counter.text = "FPS  %d" % roundi(Engine.get_frames_per_second())
	)
	add_child(timer)
	timer.start()
