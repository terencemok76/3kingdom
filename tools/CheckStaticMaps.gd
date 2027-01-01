# Validate the plain .tscn files without starting a battle or attaching game scripts.
extends SceneTree

const BASE = "res://scenes/battle/maps/cities/"

func _initialize() -> void:
    call_deferred("verify")

func verify() -> void:
    var shots := "--shots" in OS.get_cmdline_user_args()
    var count := 0
    var keep := []
    var fields_by_key := {}
    var folders: Array[String] = []
    for dir in DirAccess.get_directories_at(BASE):
        var folder := BASE+dir+"/"
        var entry: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder+"battlefield.json"))
        if dir != "%02d_%s" % [int(entry.cityId),entry.cityKey] or fields_by_key.has(entry.sceneKey):
            push_error(folder)
            quit(1)
            return
        var variants: Array[String] = []
        var ids := {}
        for field in entry.fieldMaps:
            var key := str(field.id).to_lower()
            if ids.has(key) or key.is_empty() or not key.is_valid_filename() or field.get("weight",1)<0:
                push_error("Invalid field "+folder+key)
                quit(1)
                return
            ids[key] = true
            if not field.enabled: continue
            var pair: String = folder+"field/"+field.id+"/"
            for facing in ["NE","NW"]:
                if not ResourceLoader.exists(pair+facing+".tscn"):
                    push_error("Missing field "+pair+facing)
                    quit(1)
                    return
            variants.append(pair)
        if not variants.has(folder+"field/01_Default/"):
            push_error("Missing enabled default "+folder)
            quit(1)
            return
        fields_by_key[entry.sceneKey] = variants
        if entry.cityId == 9: continue
        for tier in entry.siegeSizes:
            folders.append(folder+"siege/"+tier+"/")
    if folders.size()!=235 or fields_by_key.size()!=48:
        push_error("Incomplete city catalog")
        quit(1)
        return
    for dir in folders:
        for facing in ["NE","NW"]:
            var path: String = dir+facing+".tscn"
            var packed := load(path)
            keep.append(packed)
            var scene: Node2D = packed.instantiate()
            var ground: ColorRect = scene.get_node("LuoValley" if scene.has_node("LuoValley") else "Land")
            var mask: Texture2D = ground.material.get_shader_parameter("land" if scene.has_node("LuoValley") else "layout_mask")
            var ok := mask != null and mask.get_size() == Vector2(25,25) and scene.get_node("Engineering").tile_set != null
            if ground.get_instance_shader_parameter("quarter_turn") == true: ok = false
            for node in scene.find_children("*","",true,false):
                if node.get_script() != null: ok = false
            ok = ok and scene.has_node("Rampart/Gatehouse/Tower") and scene.has_meta("ditch")
            ok = ok and scene.get_node("Rampart").find_children("Wall*","Node2D",false,false).size() == 23
            ok = ok and scene.get_meta("west") == (facing == "NW")
            if not ok:
                push_error(path)
                quit(1)
                return
            var town := dir.trim_prefix(BASE).get_slice("/",0)
            if shots and dir.ends_with("/03_Large/") and town in ["30_Xiangyang","31_Jiangling","29_Hanzhong"]:
                root.add_child(scene)
                scene.scale = Vector2.ONE * 0.46
                scene.position = root.get_visible_rect().size/2 - Vector2(64,800)*0.46
                for frame in 5: await RenderingServer.frame_post_draw
                root.get_texture().get_image().save_jpg("user://siege-"+town+"-"+facing+".jpg",0.96)
            scene.free()
            count += 1
    for facing in ["NE","NW"]:
        var capital: Node = load(BASE+"09_Luoyang/siege/05_Capital/"+facing+".tscn").instantiate()
        var city: Node2D = capital.get_node("MapRoot/LuoyangPlain")
        var surface: ShaderMaterial = city.get_node("LuoValley").material
        var wall: Node2D = city.get_node("Rampart")
        if city.owner != capital or city.get_meta("west") != (facing == "NW") or not city.has_meta("ditch") or \
                surface.get_shader_parameter("west") != (facing == "NW") or not surface.get_shader_parameter("siege") or \
                not surface.get_shader_parameter("capital_detail") or surface.get_shader_parameter("land").get_size() != Vector2(25,25) or \
                not city.get_node("Engineering").tile_set or capital.get_node("MapRoot/GroundLayer").get_used_cells().size() != 625 or \
                not wall.has_node("Gatehouse/Tower") or wall.find_children("Wall*","Node2D",false,false).size() != 23 or \
                capital.get_node("MapRoot/GroundLayer").visible or capital.get_node("UiLayer").visible:
            push_error("Combined capital "+facing)
            quit(1)
            return
        if shots:
            city.reparent(root, false)
            city.scale = Vector2.ONE * 0.46
            city.position = root.get_visible_rect().size/2 - Vector2(64,800)*0.46
            for frame in 5: await RenderingServer.frame_post_draw
            root.get_texture().get_image().save_jpg("user://siege-Luoyang-"+facing+".jpg",0.96)
            city.free()
        capital.free()
        count += 1
    var fields := 0
    for file in fields_by_key:
        if file=="Luoyang": continue
        for pair in fields_by_key[file]:
            if not await verify_region(file,pair,shots and pair.ends_with("/01_Default/")):
                push_error("Combined field "+pair)
                quit(1)
                return
            count += 2
        fields += 1
    if fields!=47:
        push_error("Field count")
        quit(1)
        return
    for pair in fields_by_key["Luoyang"]:
        if not await verify_region("Luoyang",pair,shots and pair.ends_with("/01_Default/")):
            push_error("Luoyang field "+pair)
            quit(1)
            return
        count += 2
    print("STATIC SCENES PASS ",count)
    quit()

func verify_field_scenario(battle: Node) -> bool:
    var expected := "res://data/scenarios/battle/cities/"+battle.scene_file_path.trim_prefix(BASE).get_basename()+".tres"
    var scenario: Resource = battle.get("ScenarioDefinition")
    if scenario == null or scenario.resource_path != expected:
        push_error("Expected field scenario "+expected)
        return false
    return true

func verify_region(file: String, folder: String, shots: bool) -> bool:
    var east: Node = load(folder+"NE.tscn").instantiate()
    var west: Node = load(folder+"NW.tscn").instantiate()
    var original: Node2D = east.get_node("MapRoot/RegionalField")
    var turned: Node2D = west.get_node("MapRoot/RegionalField")
    var center := Vector2(64,800)
    var ok := true
    for battle in [east,west]:
        ok = ok and verify_field_scenario(battle)
        var art: Node2D = battle.get_node("MapRoot/RegionalField")
        var land: ColorRect = art.get_node("Land")
        var mask: Texture2D = land.material.get_shader_parameter("layout_mask")
        var works: TileMapLayer = art.get_node("Engineering")
        ok = ok and art.owner == battle and art.get_meta("west")== (battle==west)
        ok = ok and (land.get_instance_shader_parameter("quarter_turn") == true) == (battle == west)
        var yongqiu := folder.ends_with("12_Chenliu/field/02_Yongqiu/")
        if art.has_node("Earthwork") or yongqiu or folder.ends_with("04_Jinyang/field/02_Daling/"):
            var bank: Polygon2D = art.get_node("Earthwork")
            ok = ok and bank.scene_file_path == "res://scenes/battle/maps/shared/components/Earthwork.tscn"
            ok = ok and bank.position == center and bank.material.get_shader_parameter("use_mask") == true
            ok = ok and (bank.get_instance_shader_parameter("quarter_turn") == true) == (battle == west)
            var footprint: Image = bank.material.get_shader_parameter("layout_mask").get_image()
            var objects: TileMapLayer = battle.get_node("MapRoot/ObjectLayer")
            var total := 0
            for y in 25:
                for x in 25:
                    var cell := Vector2i(x,y) if battle == east else Vector2i(y,24-x)
                    var filled := footprint.get_pixel(x,y).r > 0.5
                    if filled: total += 1
                    ok = ok and filled == (objects.get_cell_source_id(cell) == 5)
            ok = ok and total > 0
            if yongqiu or folder.contains("04_Jinyang"): ok = ok and total == (104 if yongqiu else 77)
        if art.has_meta("turn_exits"):
            # Validate the actual art mask, including the absence of extra hills.
            var pixels := mask.get_image()
            var layer: TileMapLayer = battle.get_node("MapRoot/ObjectLayer")
            var hills := 0
            for y in 25:
                for x in 25:
                    var cell := Vector2i(x,y) if battle == east else Vector2i(y,24-x)
                    var mark := pixels.get_pixel(x,y)
                    var hill := mark.a8 == 255 and mark.b8 == 64
                    if hill: hills += 1
                    ok = ok and hill == (layer.get_cell_source_id(cell) == 4)
            var first := folder.ends_with("01_Default/")
            var expected_hills := 0
            if file == "City10": expected_hills = 66 if first else 39
            if file == "City11" and not first: expected_hills = 182
            if file in ["City10","City11","City12"]: ok = ok and hills == expected_hills
        for channel in ["land","trail","field"]:
            var atlas: Texture2D = land.material.get_shader_parameter(channel)
            ok = ok and atlas != null and atlas.resource_path.begins_with("res://assets/battle/regions/")
        ok = ok and not battle.get_node("UiLayer").visible and not battle.get_node("MapRoot/GroundLayer").visible
        ok = ok and battle.get_node("MapRoot/GroundLayer").get_used_cells().size()==625
        ok = ok and mask.get_size()==Vector2(25,25) and works.tile_set.has_source(0) and works.tile_set.has_source(8)
        ok = ok and (art.transform*works.transform).is_equal_approx(Transform2D.IDENTITY)
        for node in art.find_children("*","",true,false):
            if node.get_script()!=null: ok = false
    var sprites := original.find_children("*","Sprite2D",true,false)
    ok = ok and sprites.size()==turned.find_children("*","Sprite2D",true,false).size()
    for sprite in sprites:
        var other: Sprite2D = turned.get_node(original.get_path_to(sprite))
        var point: Vector2 = sprite.position
        var origin := Vector2.ZERO if sprite.get_parent()==original.get_node("Relief") else center
        point -= origin
        var expected := origin + Vector2(2*point.y,-0.5*point.x)
        if not sprite.has_meta("jetty") and expected.distance_to(other.position)>0.01: ok = false
        if sprite.texture != other.texture or not other.texture.resource_path.begins_with("res://assets/battle/"): ok = false
        if sprite.flip_h==other.flip_h or sprite.scale!=other.scale or other.rotation!=0: ok = false
        for tag in ["jetty","outpost","building","rock"]:
            if sprite.has_meta(tag):
                var g: Vector2i = sprite.get_meta(tag)
                var dest := Vector2i(g.y,24-g.x)
                if other.get_meta(tag)!=dest or west.get_node("MapRoot/GroundLayer").local_to_map(other.position)!=dest: ok = false
    for span in original.get_node("Relief").get_children():
        if not span.has_meta("span"): continue
        var other: Node2D = turned.get_node(original.get_path_to(span))
        var cells: PackedVector2Array = other.get_meta("span")
        for g in span.get_meta("span"):
            if not cells.has(Vector2(g.y,24-g.x)): ok = false
        var anchor: Vector2 = west.get_node("MapRoot/GroundLayer").map_to_local(Vector2i(cells[0]))-center
        if other.position!=anchor or other.transform.x!= -span.transform.x or other.transform.y!=span.transform.y: ok = false
    if shots and ok and file.get_basename() in ["Xiapi","Ye","Jianye","Hanzhong","Xiangyang","Jiangling","Jinyang","City01","City48","City37","City26"]:
        for art in [original,turned]:
            for child in art.find_children("*","",true,false): child.owner = art
            art.owner = null
            art.get_parent().remove_child(art)
            root.add_child(art)
            art.scale = Vector2.ONE * 0.46
            art.position = root.get_visible_rect().size/2 - center*0.46
            for frame in 4: await RenderingServer.frame_post_draw
            var suffix := "-NW" if art==turned else ""
            root.get_texture().get_image().save_jpg("user://field-"+file.get_basename()+suffix+".jpg",0.96)
            root.remove_child(art)
        original.free()
        turned.free()
    east.free()
    west.free()
    return ok
