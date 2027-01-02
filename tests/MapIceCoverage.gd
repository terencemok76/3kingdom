extends SceneTree

# Render only the ice contribution, independent of snow and the blue water wash.
func _initialize():
	run.call_deferred()

func run():
	var viewport := SubViewport.new()
	viewport.size = Vector2i(1254, 1254)
	viewport.transparent_bg = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(viewport)
	var sprite := Sprite2D.new()
	sprite.texture = preload("res://assets/map/china_map_v3.png")
	sprite.centered = false
	var shader := Shader.new()
	shader.code = """
shader_type canvas_item;
render_mode unshaded;
#include "res://assets/map/season_wash.gdshaderinc"
uniform float winter;
void fragment() {
    float ice = painted_water(COLOR.rgb) * bank_ice(TEXTURE, UV, TEXTURE_PIXEL_SIZE, winter);
    COLOR = vec4(vec3(1.0), ice);
}
"""
	var material := ShaderMaterial.new()
	material.shader = shader
	sprite.material = material
	viewport.add_child(sprite)
	var prior := 0
	for weight in [0.0, .20, .25, .475, .70, .75, 1.0]:
		material.set_shader_parameter("winter", weight)
		await RenderingServer.frame_post_draw
		var image := viewport.get_texture().get_image()
		var bounds := image.get_used_rect()
		var bay := image.get_region(Rect2i(910, 90, 220, 200)).get_used_rect()
		var river := image.get_region(Rect2i(470, 120, 270, 170)).get_used_rect()
		var coverage := 0
		image.convert(Image.FORMAT_RGBA8)
		for value in image.get_data().to_int32_array():
			coverage += (value >> 24) & 255
		print("SE4C winter ", weight, " ice px ", coverage / 255.0, " bounds ", bounds)
		var expected: bool = weight > .30
		if bounds.end.y > 290 or bay.has_area() != expected or river.has_area() != expected or (expected and coverage <= prior) or (not expected and coverage > 0):
			quit(1)
			return
		prior = coverage
	quit()
