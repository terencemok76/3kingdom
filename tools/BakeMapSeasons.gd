extends SceneTree

# Bake the same native-size, scenery-only plates used in the seasonal gallery.
# Run with the rendering device enabled and --audio-driver Dummy.
func _initialize():
	bake.call_deferred()

func bake():
	var view := SubViewport.new()
	view.size = Vector2i(1254, 1254)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var layer := Sprite2D.new()
	layer.centered = false
	layer.texture = preload("res://assets/map/china_map_v3.png")
	var material := ShaderMaterial.new()
	material.shader = preload("res://assets/map/seasons.gdshader")
	layer.material = material
	view.add_child(layer)
	var seasons := ["spring", "summer", "autumn", "winter"]
	for i in seasons.size():
		material.set_shader_parameter("season", i)
		await RenderingServer.frame_post_draw
		var image := view.get_texture().get_image()
		image.convert(Image.FORMAT_RGB8)
		var texture := PortableCompressedTexture2D.new()
		texture.keep_compressed_buffer = true
		texture.create_from_image(image, PortableCompressedTexture2D.COMPRESSION_MODE_LOSSLESS)
		var path := "res://assets/map/season_%s.res" % seasons[i]
		if ResourceSaver.save(texture, path) != OK:
			quit(1)
			return
		print("Baked ", path)
		var saved := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as Texture2D
		if saved == null or saved.get_size() != Vector2(view.size):
			quit(1)
			return
	quit()
