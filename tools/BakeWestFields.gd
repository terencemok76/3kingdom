# Offline authoring only. NE owns all artwork, NW overrides transforms and tactical data.
extends SceneTree

const BASE := "res://scenes/battle/maps/cities/"
const ART := "MapRoot/RegionalField"
const LIGHT := "res://assets/battle/shared/shaders/northwest.gdshader"

func turn(g: Vector2i) -> Vector2i:
    return Vector2i(g.y,24-g.x)

func project(p: Vector2) -> Vector2:
    return Vector2(2*p.y,-p.x*0.5)

func node_header(n: Node, parent: String) -> String:
    return '\n[node name="%s" parent="%s" index="%d"]\n' % [n.name,parent,n.get_index()]

func position_line(p: Vector2) -> String:
    return "position = Vector2(%.5f, %.5f)\n" % [p.x,p.y]

func bake(file: String, folder: String) -> bool:
    var path := folder+"NE.tscn"
    var scenario := "res://data/scenarios/battle/cities/"+folder.trim_prefix(BASE)+"NW.tres"
    var battle: Node = load(path).instantiate()
    var map := battle.get_node("MapRoot")
    var plain := battle.get_node(ART)
    var ground: TileMapLayer = map.get_node("GroundLayer")
    var center := ground.map_to_local(Vector2i(12,12))
    var deployment := TileMapLayer.new()
    deployment.tile_set = map.get_node("OverlayLayer").tile_set
    var definition: Resource = battle.call("BakeWestCorners",deployment)
    if not definition or deployment.get_used_cells().size()!=24:
        push_error("Deployment "+file)
        return false
    var data := '[gd_scene format=4]\n\n[ext_resource type="PackedScene" path="%s" id="1_base"]\n' % path
    data += '[ext_resource type="Resource" path="%s" id="2_west"]\n' % scenario
    data += '[ext_resource type="Shader" path="%s" id="3_light"]\n' % LIGHT
    data += '\n[sub_resource type="ShaderMaterial" id="Daylight"]\nshader = ExtResource("3_light")\n'
    if file=="Hanzhong.tscn":
        data += '\n[sub_resource type="ShaderMaterial" id="Painted"]\nshader = ExtResource("3_light")\nshader_parameter/paper_cutout = true\n'
    data += '\n[node name="%s" instance=ExtResource("1_base")]\nScenarioDefinition = ExtResource("2_west")\n' % battle.name
    for layer in map.get_children():
        if not layer is TileMapLayer: continue
        var overlay: bool = layer == map.get_node("OverlayLayer")
        if not overlay and layer.get_used_cells().is_empty(): continue
        var target := TileMapLayer.new()
        target.tile_set = layer.tile_set
        if overlay:
            target.tile_map_data = deployment.tile_map_data
        else:
            for cell in layer.get_used_cells():
                var source: int = layer.get_cell_source_id(cell)
                var alt: int = layer.get_cell_alternative_tile(cell)
                if layer.name=="ObjectLayer" and source==8: alt ^= TileSetAtlasSource.TRANSFORM_FLIP_H
                target.set_cell(turn(cell),source,layer.get_cell_atlas_coords(cell),alt)
        data += node_header(layer,"MapRoot")
        data += 'tile_map_data = PackedByteArray("%s")\n' % Marshalls.raw_to_base64(target.tile_map_data)
        target.free()
    deployment.free()
    data += node_header(plain,"MapRoot")+"metadata/west = true\n"
    data += node_header(plain.get_node("Land"),ART)+"instance_shader_parameters/quarter_turn = true\n"
    var relief := plain.get_node("Relief")
    for span in relief.get_children():
        if not span.has_meta("span"): continue
        # Flip the uprights about the bridge foot. An eastward deck now runs
        # toward decreasing Y, so its far end becomes the first drawn cell.
        var cells := PackedVector2Array()
        for g in span.get_meta("span"): cells.append(Vector2(turn(Vector2i(g))))
        if cells[0].y > cells[-1].y: cells.reverse()
        data += node_header(span,ART+"/Relief")
        data += position_line(ground.map_to_local(Vector2i(cells[0]))-center)
        data += "scale = Vector2(-1, 1)\nmetadata/span = "+var_to_str(cells)+"\n"
    for sprite in plain.find_children("*","Sprite2D",true,false):
        var pos: Vector2 = sprite.position
        if sprite.get_parent() == relief:
            data += node_header(sprite,ART+"/Relief")
            pos = project(pos)
        else:
            data += node_header(sprite,ART)
            pos = center + project(pos-center)
            for tag in ["building","outpost","jetty","rock"]:
                if not sprite.has_meta(tag): continue
                var cell := turn(sprite.get_meta(tag))
                data += "metadata/%s = Vector2i(%d, %d)\n" % [tag,cell.x,cell.y]
                if tag=="jetty": pos = ground.map_to_local(cell)+Vector2(-18,-9)
        data += position_line(pos)
        data += 'material = SubResource("%s")\n' % ("Painted" if sprite.has_meta("rock") else "Daylight")
        data += "flip_h = %s\n" % str(not sprite.flip_h)
    battle.free()
    if ResourceSaver.save(definition,scenario)!=OK: return false
    var out := FileAccess.open(folder+"NW.tscn",FileAccess.WRITE)
    if not out: return false
    out.store_string(data)
    out.close()
    return true

func _initialize() -> void:
    if not "--write-west-fields" in OS.get_cmdline_user_args():
        quit(1)
        return
    var count := 0
    for city in DirAccess.get_directories_at(BASE):
        var folder := BASE+city+"/"
        var entry: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder+"battlefield.json"))
        if entry.cityId == 9: continue
        var file: String = entry.sceneKey+".tscn"
        # The original deployment files belong only to the original layout.
        if not bake(file,folder+"field/01_Default/"):
            push_error("Cannot bake "+file)
            quit(1)
            return
        count += 1
    print("WEST FIELDS ",count)
    quit(0 if count==47 else 1)
