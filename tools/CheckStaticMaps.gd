# Validate the plain .tscn files without starting a battle or attaching game scripts.
extends SceneTree

const BASE = "res://scenes/battle/maps/"

func _initialize() -> void:
    call_deferred("verify")

func verify() -> void:
    var shots := "--shots" in OS.get_cmdline_user_args()
    var count := 0
    var keep := []
    var folders := ["field","field/west"]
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
        if found != (48 if dir.begins_with("field") else 49 if dir=="siege" else 47):
            push_error("Count "+dir)
            quit(1)
            return
    print("STATIC SCENES PASS ",count)
    quit()
