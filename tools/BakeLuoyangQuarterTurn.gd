# Offline only. Regenerate the combined NW scene and deployment from Luoyang NE.
extends SceneTree

const EAST := "res://scenes/battle/maps/cities/09_Luoyang/field/01_Default/NE.tscn"
const WEST := "res://scenes/battle/maps/cities/09_Luoyang/field/01_Default/NW.tscn"
const PLAIN := "MapRoot/LuoyangPlain"
const LIGHT := "res://assets/battle/shared/shaders/northwest.gdshader"

# Each annex and its shadow form one group with an NE house. Their image
# centres are deliberately off-grid and cannot be rounded to separate cells.
const ANNEXES := {
    "settlements209": ["Shadow210", Vector2i(9,11), 91.0, 0.41],
    "settlements211": ["Shadow212", Vector2i(15,11), 91.0, 0.41],
    "settlements213": ["Shadow214", Vector2i(7,19), 83.0, 0.30],
    "settlements215": ["Shadow216", Vector2i(17,20), 83.0, 0.30],
}

func annex_positions(art: Node, ground: TileMapLayer) -> Dictionary:
    var placements := {}
    if art.has_meta("ferry"): return placements
    for name in ANNEXES:
        var spec: Array = ANNEXES[name]
        var shadow: Sprite2D = art.get_node(spec[0])
        var sun := Vector2(float(spec[2])*0.12,0)
        var delta := shadow.position-sun-ground.map_to_local(spec[1])
        var house := turn(spec[1])
        # Rotate the foot about the house in 2:1 projection. Leave enough room
        # for the upright roof and keep the yard one depth row ahead or behind.
        var offset := Vector2(signf(delta.y)*106.0,-signf(delta.x)*32.0)
        var foot := ground.map_to_local(house)+offset
        var lift := Vector2(0,float(spec[2])*float(spec[3]))
        placements[name] = [foot-lift,house,lift,19 if offset.y < 0 else 21]
        placements[spec[0]] = [foot+sun,house]
    return placements

# Only mirror known scenery. Leave labels, flags and tactical objects alone.
func facing_material(sprite: Sprite2D) -> String:
    if str(sprite.name).begins_with("Shadow"): return "FootShadow"
    if sprite.has_meta("jetty"): return "Daylight"
    match sprite.texture.resource_path:
        "res://assets/battle/cities/09_Luoyang/quay.png": return "Daylight"
        "res://assets/battle/cities/09_Luoyang/ferry.png": return "Daylight"
        "res://assets/battle/cities/09_Luoyang/settlements.png": return "Painted"
        "res://assets/battle/regions/peaks.png", "res://assets/battle/regions/groves.png": return "Daylight"
    return ""

func turn(g: Vector2i) -> Vector2i:
    return Vector2i(g.y,24-g.x)

func override_node(node: Node, parent: String) -> String:
    return '\n[node name="%s" parent="%s" index="%d"]\n' % [node.name,parent,node.get_index()]

func _initialize():
    var ferry := "--write-ferry-nw" in OS.get_cmdline_user_args()
    if not ferry and not "--write-luoyang-nw" in OS.get_cmdline_user_args():
        quit(1)
        return
    var east := EAST.replace("01_Default","02_Ferry") if ferry else EAST
    var west := WEST.replace("01_Default","02_Ferry") if ferry else WEST
    var scenario := west.replace("scenes/battle/maps/cities/", "data/scenarios/battle/cities/").get_basename()+".tres"
    var battle: Node = load(east).instantiate()
    var map := battle.get_node("MapRoot")
    var ground: TileMapLayer = map.get_node("GroundLayer")
    var overlay := TileMapLayer.new()
    overlay.tile_set = map.get_node("OverlayLayer").tile_set
    var definition: Resource = battle.call("BakeWestCorners",overlay)
    if not definition or overlay.get_used_cells().size()!=24:
        push_error("Invalid Luoyang deployment")
        quit(1)
        return
    var data := '[gd_scene format=4]\n\n[ext_resource type="PackedScene" path="%s" id="1_base"]\n' % east
    data += '[ext_resource type="Resource" path="%s" id="2_west"]\n' % scenario
    data += '[ext_resource type="Shader" path="%s" id="3_light"]\n' % LIGHT
    for style in ["Painted","Daylight","FootShadow"]:
        data += '\n[sub_resource type="ShaderMaterial" id="%s"]\nshader = ExtResource("3_light")\n' % style
        if style == "Painted": data += "shader_parameter/paper_cutout = true\n"
        if style == "FootShadow": data += "shader_parameter/ground_shadow = true\n"
    data += '\n[node name="%s" instance=ExtResource("1_base")]\nScenarioDefinition = ExtResource("2_west")\n' % battle.name
    for layer in map.get_children():
        if not layer is TileMapLayer: continue
        if layer != map.get_node("OverlayLayer") and layer.get_used_cells().is_empty(): continue
        var target := TileMapLayer.new()
        target.tile_set = layer.tile_set
        if layer == map.get_node("OverlayLayer"):
            target.tile_map_data = overlay.tile_map_data
        else:
            for cell in layer.get_used_cells():
                target.set_cell(turn(cell),layer.get_cell_source_id(cell),layer.get_cell_atlas_coords(cell),layer.get_cell_alternative_tile(cell))
        data += override_node(layer,"MapRoot")
        data += 'tile_map_data = PackedByteArray("%s")\n' % Marshalls.raw_to_base64(target.tile_map_data)
        target.free()
    overlay.free()
    var art := battle.get_node(PLAIN)
    var annexes := annex_positions(art,ground)
    data += override_node(art,"MapRoot")+"metadata/west = true\n"
    data += override_node(art.get_node("LuoValley"),PLAIN)+"instance_shader_parameters/quarter_turn = true\n"
    var count := 0
    for sprite in art.find_children("*","Sprite2D",true,false):
        var pos: Vector2 = sprite.position
        if annexes.has(str(sprite.name)):
            var placement: Array = annexes[str(sprite.name)]
            data += override_node(sprite,PLAIN)
            pos = placement[0]
            var house: Vector2i = placement[1]
            data += "metadata/annex_house = Vector2i(%d, %d)\n" % [house.x,house.y]
            if placement.size() == 4:
                data += "metadata/annex_foot = Vector2(0, %.4f)\n" % placement[2].y
                data += "z_index = %d\n" % placement[3]
        elif sprite.get_parent() == art.get_node("Relief"):
            # These anchors are relative to (12,12). Undo the 2:1 projection before turning.
            data += override_node(sprite,PLAIN+"/Relief")
            pos = Vector2(2*pos.y,-0.5*pos.x)
        else:
            data += override_node(sprite,PLAIN)
            # Preserve billboard elevation and the sunlight offset of each shadow.
            var cell := ground.local_to_map(pos if str(sprite.name).begins_with("Shadow") else pos+Vector2(0,22))
            for tag in ["building","jetty"]:
                if sprite.has_meta(tag):
                    cell = sprite.get_meta(tag)
                    data += "metadata/%s = Vector2i(%d, %d)\n" % [tag,turn(cell).x,turn(cell).y]
            pos += ground.map_to_local(turn(cell))-ground.map_to_local(cell)
            if sprite.has_meta("jetty") and not ferry:
                # Put the pier end on the upper bank, keeping the boats on the river cell.
                pos = ground.map_to_local(turn(sprite.get_meta("jetty"))) + Vector2(-21,-10.5)
        var style := facing_material(sprite)
        if style != "":
            data += 'material = SubResource("%s")\n' % style
            if style != "FootShadow":
                data += "flip_h = %s\n" % str(not sprite.flip_h)
        data += "position = Vector2(%.4f, %.4f)\n" % [pos.x,pos.y]
        count += 1
    battle.free()
    if ResourceSaver.save(definition,scenario)!=OK:
        quit(1)
        return
    var out := FileAccess.open(west,FileAccess.WRITE)
    out.store_string(data)
    out.close()
    print("Luoyang NW authored: ",count," upright sprites")
    quit()
