extends SceneTree

# Run with --headless --audio-driver Dummy --script res://tests/CheckMapSails.gd
func _initialize() -> void:
    check.call_deferred()

func check() -> void:
    var map = load("res://scenes/map/MapScene.tscn").instantiate()
    root.add_child(map)
    var layer = map.get_node("WorldRoot/MapSails")
    var terrain = map.get_node("WorldRoot/BackgroundSprite")
    var image: Image = terrain.texture.get_image()
    if layer.paths.size() != 4 or layer.z_index <= terrain.z_index or layer.z_index >= map.get_node("WorldRoot/RoutesLayer").z_index:
        push_error("Missing sailing routes or incorrect layer order")
        quit(1)
        return
    for i in layer.paths.size():
        var path: Curve2D = layer.paths[i]
        # Include the entire waterline and a half-step safety margin. The
        # coastal wake splays out from the centre line by up to 4.61 pixels.
        var radius := 0.70 if i < 2 else 5.20
        var steps := ceili(path.get_baked_length() / 0.08)
        for n in range(steps + 1):
            var point := path.sample_baked(path.get_baked_length() * n / steps)
            for y in range(floori(point.y - radius), floori(point.y + radius) + 1):
                for x in range(floori(point.x - radius), floori(point.x + radius) + 1):
                    var nearest := point.clamp(Vector2(x,y), Vector2(x+1,y+1))
                    if point.distance_squared_to(nearest) > radius * radius:
                        continue
                    var ink := image.get_pixel(x,y)
                    if minf(ink.g, ink.b) - ink.r < 0.052 or ink.b < 0.18:
                        push_error("Sailing route %d touches shore at %d,%d" % [i,x,y])
                        quit(1)
                        return
        print("PASS lane %d, %d waterline samples" % [i, steps + 1])
    quit()
