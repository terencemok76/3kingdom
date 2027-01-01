# Offline final pass for the bake output. Never run when opening a game.
extends SceneTree

const BASE = "res://scenes/battle/maps/shared/walls/"
var failed := false

func save_scene(root: Node, path: String) -> void:
    var scene := PackedScene.new()
    if scene.pack(root) != OK or ResourceSaver.save(scene,path) != OK:
        push_error("Cannot save " + path)
        failed = true

# Group contiguous opaque surfaces only. Preserve texture order and local pivots.
func batch(part: Node2D) -> void:
    var current: Polygon2D
    for child in part.get_children():
        if not child is Polygon2D or child.color.a != 1.0:
            current = null
            continue
        if current == null or current.texture != child.texture:
            current = Polygon2D.new()
            current.texture = child.texture
            current.name = "Surface"
            part.add_child(current,true)
            part.move_child(current,child.get_index())
            current.owner = part
        var start := current.polygon.size()
        var vertices := current.polygon
        var colors := current.vertex_colors
        var faces := current.polygons
        for point in child.polygon:
            vertices.append(child.transform * point)
            colors.append(child.color)
        faces.append(PackedInt32Array(range(start,vertices.size())))
        current.polygon = vertices
        current.vertex_colors = colors
        current.polygons = faces
        if child.texture:
            var uv := current.uv
            uv.append_array(child.uv)
            current.uv = uv
        child.free()

func _initialize() -> void:
    if not "--pack-new-fronts" in OS.get_cmdline_user_args():
        quit(1)
        return
    DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(BASE+"sections"))
    var total := 0
    for file in DirAccess.get_files_at(BASE):
        if not file.ends_with(".tscn"): continue
        var front: Node2D = load(BASE+file).instantiate()
        var parts := {}
        for child in front.get_children():
            if not str(child.name).begins_with("Wall") or child.scene_file_path != "": continue
            var kind := "Tower" if child.has_node("Tower") else "Panel"
            var path := BASE+"sections/"+file.get_basename()+kind+".tscn"
            var index := child.get_index()
            var label := child.name
            var pivot: Vector2 = child.position
            if not parts.has(kind):
                front.remove_child(child)
                child.position = Vector2.ZERO
                child.name = kind
                for piece in child.get_children(): piece.owner = child
                batch(child)
                save_scene(child,path)
                parts[kind] = load(path)
            child.free()
            var panel: Node2D = parts[kind].instantiate()
            panel.name = label
            panel.position = pivot
            front.add_child(panel)
            front.move_child(panel,index)
            panel.owner = front
        if parts.size() == 2 and not failed:
            save_scene(front,BASE+file)
            total += 1
        front.free()
    print("WALL KITS ",total)
    quit(1 if failed else 0)
