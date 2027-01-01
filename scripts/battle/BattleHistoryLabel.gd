extends Label

# Keep the full plain tooltip accessible. Each section can contain its own line breaks.
var history_sections: PackedStringArray

func _make_custom_tooltip(_for_text: String) -> Control:
	if history_sections.is_empty():
		return null
	var panel := PanelContainer.new()
	panel.name = "BattleHistoryTooltip"
	var style := StyleBoxFlat.new()
	style.bg_color = Color("191811")
	style.border_color = Color("b58b45")
	style.set_border_width_all(1)
	style.set_corner_radius_all(5)
	style.set_content_margin_all(14)
	panel.add_theme_stylebox_override("panel", style)
	var lines := VBoxContainer.new()
	lines.add_theme_constant_override("separation", 6)
	panel.add_child(lines)
	var sizes := [20, 15, 17, 16, 15]
	var colors := ["ffda87", "d4be93", "fff5df", "e5cb95", "e0dbc9"]
	for i in history_sections.size():
		if history_sections[i].is_empty():
			continue
		if i == 4:
			lines.add_child(HSeparator.new())
		var line := Label.new()
		line.text = history_sections[i]
		line.custom_minimum_size.x = 460
		line.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		line.add_theme_font_size_override("font_size", sizes[i])
		line.add_theme_color_override("font_color", Color(colors[i]))
		lines.add_child(line)
	return panel
