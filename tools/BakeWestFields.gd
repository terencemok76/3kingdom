# Offline only. Generate inherited NW field scenes from the 48 authored NE maps.
extends SceneTree

const BASE := "res://scenes/battle/"
const FIELD := BASE+"field/"
const ART := BASE+"maps/field/"
const SCENARIOS := "res://data/scenarios/battle/west/"

func _initialize() -> void:
    if not "--write-west-fields" in OS.get_cmdline_user_args():
        quit(1)
        return
    DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(SCENARIOS))
    for folder in [FIELD, ART]:
        DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(folder+"west"))
    var count := 0
    for file in DirAccess.get_files_at(ART):
        if not file.ends_with(".tscn"): continue
        var path := FIELD+"FieldBattle"+file
        var battle: Node = load(path).instantiate()
        # Xiapi's two rivers otherwise isolate the entire northern corner.
        # Add a second crossing on the source copy before transposing its cells.
        if file=="Xiapi.tscn":
            var objects: TileMapLayer = battle.get_node("MapRoot/ObjectLayer")
            for x in [7,8]:
                var source := Vector2i(x,17)
                objects.set_cell(Vector2i(x,5),8,objects.get_cell_atlas_coords(source),objects.get_cell_alternative_tile(source))
        var data := inherited_scene(path,battle.name)
        var deployment := TileMapLayer.new()
        deployment.tile_set = battle.get_node("MapRoot/OverlayLayer").tile_set
        var definition: Resource = battle.call("BakeWestCorners",deployment)
        var scenario := SCENARIOS+file.get_basename()+".tres"
        if definition==null or ResourceSaver.save(definition,scenario)!=OK:
            push_error("Cannot bake "+scenario)
            quit(1)
            return
        data = data.replace("[node name=", '[ext_resource type="Resource" path="%s" id="2_west"]\n\n[node name=' % scenario)
        data += 'ScenarioDefinition = ExtResource("2_west")\n'
        for layer in battle.get_node("MapRoot").get_children():
            if not layer is TileMapLayer or layer.get_used_cells().is_empty(): continue
            var target := TileMapLayer.new()
            target.tile_set = layer.tile_set
            for cell in layer.get_used_cells():
                if layer.name=="OverlayLayer":
                    target.tile_map_data = deployment.tile_map_data
                    break
                var source: int = layer.get_cell_source_id(cell)
                var alt: int = layer.get_cell_alternative_tile(cell)
                if layer.name=="ObjectLayer" and source==8: alt ^= TileSetAtlasSource.TRANSFORM_FLIP_H
                target.set_cell(Vector2i(cell.y,cell.x),source,layer.get_cell_atlas_coords(cell),alt)
            data += '\n[node name="%s" parent="MapRoot" index="%d"]\ntile_map_data = PackedByteArray("%s")\n' % [layer.name,layer.get_index(),Marshalls.raw_to_base64(target.tile_map_data)]
            target.free()
        deployment.free()
        var out := FileAccess.open(FIELD+"west/FieldBattle"+file,FileAccess.WRITE)
        out.store_string(data)
        out.close()
        var art: Node2D = load(ART+file).instantiate()
        # A diamond's local origin is (64,32). Reflect the artwork about x=64.
        # Engineering uses tactical coordinates, so cancel the parent reflection there.
        var mirror := 'position = Vector2(128, 0)\nscale = Vector2(-1, 1)\n'
        data = inherited_scene(ART+file,art.name)+mirror+"metadata/west = true\n"
        data += '\n[node name="Engineering" parent="." index="%d"]\n' % art.get_node("Engineering").get_index()+mirror
        if file=="Xiapi.tscn":
            var span: Node2D = art.get_node("Relief/Span_7_17_2_0").duplicate()
            for child in span.find_children("*","",true,false): child.owner = span
            span.position += Vector2(64,-32)*12
            span.set_meta("span",PackedVector2Array([Vector2(7,5),Vector2(8,5)]))
            var bridge := PackedScene.new()
            var bridge_path := BASE+"maps/components/sections/XiapiNorthBridge.tscn"
            if bridge.pack(span)!=OK or ResourceSaver.save(bridge,bridge_path)!=OK:
                push_error("Cannot save Xiapi crossing")
                quit(1)
                return
            span.free()
            data = data.replace("[node name=\"RegionalField\"", '[ext_resource type="PackedScene" path="%s" id="2_span"]\n\n[node name="RegionalField"' % bridge_path)
            data += '\n[node name="Span_7_5_2_0" parent="Relief" instance=ExtResource("2_span")]\n'
        out = FileAccess.open(ART+"west/"+file,FileAccess.WRITE)
        out.store_string(data)
        out.close()
        art.free()
        battle.free()
        count += 1
    print("WEST FIELDS ",count)
    quit(0 if count==48 else 1)

func inherited_scene(path: String, label: String) -> String:
    return '[gd_scene format=4]\n\n[ext_resource type="PackedScene" path="%s" id="1_base"]\n\n[node name="%s" instance=ExtResource("1_base")]\n' % [path,label]
