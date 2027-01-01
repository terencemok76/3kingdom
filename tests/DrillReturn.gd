# Run with --script res://tests/DrillReturn.gd in an isolated test profile.
extends SceneTree

func _initialize() -> void:
    create_timer(90).timeout.connect(func(): quit(1))
    run.call_deferred()

func control(key: String):
    return current_scene.find_child(key, true, false)

func run() -> void:
    change_scene_to_file("res://scenes/main/Main.tscn")
    await scene_changed
    control("BattlePrototypeButton").pressed.emit()
    for pair in [["AtlasCity",29],["FieldDirection",1],["SiegeCity",22],["SiegeSize",3],["SiegeDirection",1]]:
        var picker: OptionButton = control(pair[0])
        picker.select(picker.get_item_index(pair[1]))
        picker.item_selected.emit(picker.selected)
    if control("BattlePrototypeDialogRoot").find_child("*MoatButton", true, false):
        push_error("Obsolete moat drill still visible")
        quit(1)
        return
    for key in ["AtlasStart","SiegeStart"]:
        control(key).pressed.emit()
        await scene_changed
        for frame in 6: await RenderingServer.frame_post_draw
        var back: Button = control("DrillBack")
        if key=="AtlasStart" and not current_scene.scene_file_path.ends_with("/29_Hanzhong/field/01_Default/NW.tscn"):
            push_error("Wrong field direction")
            quit(1)
            return
        if not back or not back.is_visible_in_tree() or back.text not in ["返回","Back"]:
            push_error("Missing return button")
            quit(1)
            return
        if key=="SiegeStart":
            control("BattleOptionButton").pressed.emit()
            control("DebugButton").pressed.emit()
            for frame in 3: await RenderingServer.frame_post_draw
            if not control("BattleDebugOverlay").visible:
                push_error("Debugger not open")
                quit(1)
                return
        root.get_texture().get_image().save_jpg("user://"+key+".jpg",0.95)
        for down in [true,false]:
            var event := InputEventMouseButton.new()
            event.button_index = MOUSE_BUTTON_LEFT
            event.position = back.get_global_rect().get_center()
            event.global_position = event.position
            event.pressed = down
            root.push_input(event,true)
        await scene_changed
        for frame in 3: await RenderingServer.frame_post_draw
        if not control("SiegeStart").is_visible_in_tree() or control("AtlasCity").get_selected_id()!=29 or control("FieldDirection").selected!=1 or control("SiegeCity").get_selected_id()!=22 or control("SiegeSize").selected!=3 or control("SiegeDirection").selected!=1:
            push_error("Lost drill selection")
            quit(1)
            return
        print("RETURN PASS ",key)
    root.get_texture().get_image().save_jpg("user://returned.jpg",0.95)
    quit()
