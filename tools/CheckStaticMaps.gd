# Validate the plain .tscn files without starting a battle or attaching game scripts.
extends SceneTree

const BASE = "res://scenes/battle/maps/"

func _initialize() -> void:
    call_deferred("verify")

func verify() -> void:
    var shots := "--shots" in OS.get_cmdline_user_args()
    var count := 0
    var keep := []
    var folders := []
    for base in ["siege","siege/reverse"]:
        folders.append(base)
        for tier in [0,1,3,4]:
            folders.append(base+"/sizes/"+str(tier))
    for dir in folders:
        var files := DirAccess.get_files_at(BASE+dir)
        var found := 0
        for file in files:
            if not file.ends_with(".tscn"): continue
            found += 1
            var path: String = BASE+dir+"/"+file
            var packed := load(path)
            keep.append(packed)
            var scene: Node2D = packed.instantiate()
            var ground: ColorRect = scene.get_node("LuoValley" if scene.has_node("LuoValley") else "Land")
            var mask: Texture2D = ground.material.get_shader_parameter("land" if scene.has_node("LuoValley") else "layout_mask")
            var ok := mask != null and mask.get_size() == Vector2(25,25) and scene.get_node("Engineering").tile_set != null
            if ground.get_instance_shader_parameter("quarter_turn") == true: ok = false
            for node in scene.find_children("*","",true,false):
                if node.get_script() != null: ok = false
            if not dir.begins_with("field"):
                ok = ok and scene.has_node("Rampart/Gatehouse/Tower") and scene.has_meta("ditch")
                ok = ok and scene.get_node("Rampart").find_children("Wall*","Node2D",false,false).size() == 23
            if not ok:
                push_error(path)
                quit(1)
                return
            if shots and not dir.contains("/") and file in ["Luoyang.tscn","Xiangyang.tscn","Jiangling.tscn","Hanzhong.tscn"]:
                root.add_child(scene)
                scene.scale = Vector2.ONE * 0.46
                scene.position = root.get_visible_rect().size/2 - Vector2(64,800)*0.46
                for frame in 5: await RenderingServer.frame_post_draw
                root.get_texture().get_image().save_jpg("user://"+dir+"-"+file.get_basename()+".jpg",0.96)
            scene.free()
            count += 1
        if found != 47:
            push_error("Count "+dir)
            quit(1)
            return
    for facing in ["NE","NW"]:
        var capital: Node = load(BASE+"siege/"+facing+"/Capital/Luoyang.tscn").instantiate()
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
    for file in DirAccess.get_files_at(BASE+"field/NE"):
        if not file.ends_with(".tscn") or file=="Luoyang.tscn": continue
        if not await verify_region(file,shots):
            push_error("Combined field "+file)
            quit(1)
            return
        fields += 1
        count += 2
    if fields!=47 or Array(DirAccess.get_files_at(BASE+"field/NW")).filter(func(s): return s.ends_with(".tscn")).size()!=48:
        push_error("Field count")
        quit(1)
        return
    var east_anchors := {}
    var east_facing := {}
    var east_textures := {}
    var east_shadow_offsets := {}
    for facing in ["NE","NW"]:
        var path := BASE+"field/"+str(facing)+"/Luoyang.tscn"
        var battle: Node = load(path).instantiate()
        var art: Node2D = battle.get_node("MapRoot/LuoyangPlain")
        var works: TileMapLayer = art.get_node("Engineering")
        var mask: Texture2D = art.get_node("LuoValley").material.get_shader_parameter("land")
        var ok: bool = art.owner == battle and art.get_meta("west") == (facing == "NW")
        ok = ok and (art.get_node("LuoValley").get_instance_shader_parameter("quarter_turn") == true) == (facing == "NW")
        ok = ok and not battle.get_node("MapRoot/GroundLayer").visible and not battle.get_node("UiLayer").visible
        ok = ok and mask.get_size() == Vector2(25,25) and (art.transform * works.transform).is_equal_approx(Transform2D.IDENTITY)
        ok = ok and works.tile_set.has_source(8) and works.tile_set.has_source(0)
        ok = ok and art.transform.is_equal_approx(Transform2D.IDENTITY)
        var sprites := art.find_children("*","Sprite2D",true,false)
        var annexes := {}
        var shadows := {}
        for sprite in sprites:
            var key := art.get_path_to(sprite)
            var anchor: Vector2 = sprite.position
            var shadow := str(sprite.name).begins_with("Shadow")
            var center: Vector2 = battle.get_node("MapRoot/GroundLayer").map_to_local(Vector2i(12,12))
            if sprite.get_parent() == art:
                var ground: TileMapLayer = battle.get_node("MapRoot/GroundLayer")
                var lift := Vector2.ZERO if str(sprite.name).begins_with("Shadow") else Vector2(0,22)
                anchor = ground.map_to_local(ground.local_to_map(anchor+lift))-ground.map_to_local(Vector2i(12,12))
            if facing == "NE":
                east_anchors[key] = Vector2(2*anchor.y,-anchor.x/2)
                east_facing[key] = sprite.flip_h
                east_textures[key] = sprite.texture.resource_path
                if shadow: east_shadow_offsets[key] = sprite.position-center-anchor
            elif not east_anchors.has(key) or (not sprite.has_meta("annex_house") and not anchor.is_equal_approx(east_anchors[key])):
                push_error("Incorrect NW anchor "+str(key))
                ok = false
            else:
                if sprite.texture.resource_path != east_textures[key]: ok = false
                if sprite.has_meta("annex_house"):
                    var house: Vector2i = sprite.get_meta("annex_house")
                    if shadow:
                        shadows[house] = sprite.position
                    else:
                        var foot: Vector2 = sprite.position + sprite.get_meta("annex_foot")
                        var yard: Vector2 = foot-battle.get_node("MapRoot/GroundLayer").map_to_local(house)
                        if absf(yard.x)<100 or (sprite.z_index>20)!=(yard.y>0): ok = false
                        annexes[house] = foot + Vector2(sprite.scale.x*418*0.12,0)
                if shadow:
                    var offset: Vector2 = sprite.position-center-anchor
                    if not sprite.has_meta("annex_house") and not offset.is_equal_approx(east_shadow_offsets[key]): ok = false
                    if sprite.flip_h != east_facing[key]: ok = false
                elif sprite.has_meta("jetty") or sprite.has_meta("building") or sprite.get_parent() == art.get_node("Relief") or str(sprite.name).begins_with("settlements"):
                    if sprite.flip_h == east_facing[key] or not sprite.texture.resource_path.begins_with("res://assets/battle/remake/"):
                        push_error("Incorrect NW facing or texture "+str(key))
                        ok = false
            if sprite.rotation != 0 or sprite.scale.x <= 0 or sprite.scale.y <= 0: ok = false
        ok = ok and sprites.size() == east_anchors.size()
        if facing == "NW":
            ok = ok and annexes.size()==4 and shadows.size()==4
            for grid in annexes:
                if not shadows.has(grid) or annexes[grid].distance_to(shadows[grid]) > 0.01: ok = false
        for node in art.find_children("*","",true,false):
            if node.get_script() != null: ok = false
        if shots and ok:
            for child in art.find_children("*","",true,false):
                child.owner = art
            art.owner = null
            art.get_parent().remove_child(art)
            root.add_child(art)
            art.position = root.get_visible_rect().size/2 + (art.position - Vector2(64,800))*0.46
            art.scale *= 0.46
            for frame in 5: await RenderingServer.frame_post_draw
            var suffix := "" if facing == "NE" else "-NW"
            root.get_texture().get_image().save_jpg("user://field-Luoyang"+suffix+".jpg",0.96)
            art.free()
        battle.free()
        if not ok:
            push_error(path)
            quit(1)
            return
        count += 1
    print("STATIC SCENES PASS ",count)
    quit()

func verify_region(file: String, shots: bool) -> bool:
    var east: Node = load(BASE+"field/NE/"+file).instantiate()
    var west: Node = load(BASE+"field/NW/"+file).instantiate()
    var original: Node2D = east.get_node("MapRoot/RegionalField")
    var turned: Node2D = west.get_node("MapRoot/RegionalField")
    var center := Vector2(64,800)
    var ok := true
    for battle in [east,west]:
        var art: Node2D = battle.get_node("MapRoot/RegionalField")
        var land: ColorRect = art.get_node("Land")
        var mask: Texture2D = land.material.get_shader_parameter("layout_mask")
        var works: TileMapLayer = art.get_node("Engineering")
        ok = ok and art.owner == battle and art.get_meta("west")== (battle==west)
        ok = ok and (land.get_instance_shader_parameter("quarter_turn") == true) == (battle == west)
        for channel in ["land","trail","field"]:
            var atlas: Texture2D = land.material.get_shader_parameter(channel)
            ok = ok and atlas != null and atlas.resource_path.begins_with("res://assets/battle/remake/regions/")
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
        if sprite.texture != other.texture or not other.texture.resource_path.begins_with("res://assets/battle/remake/"): ok = false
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
        if other.position!=anchor or other.scale!=Vector2(-1,1): ok = false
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
