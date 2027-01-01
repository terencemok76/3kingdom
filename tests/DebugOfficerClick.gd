# Godot window regression for the floating battle debugger.
extends SceneTree

func _initialize() -> void:
    create_timer(90).timeout.connect(func(): quit(1))
    run.call_deferred()

func frames() -> void:
    for frame in 4: await RenderingServer.frame_post_draw

func click(point: Vector2) -> void:
    var motion := InputEventMouseMotion.new()
    motion.position = point
    motion.global_position = point
    root.push_input(motion,true)
    await process_frame
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.position = point
        event.global_position = point
        event.pressed = down
        root.push_input(event,true)
        await process_frame
    await frames()

func run() -> void:
    for scene in ["BattleScene","maps/cities/09_Luoyang/field/01_Default/NE"]:
        change_scene_to_file("res://scenes/battle/"+scene+".tscn")
        await scene_changed
        var ui := current_scene.get_node("UiLayer")
        while ui.find_child("DrillAction").disabled: await process_frame
        await frames()
        var debug := ui.get_node("BattleDebugOverlay")
        var panel := debug.get_node("Center/Panel")
        var picker: OptionButton = panel.get_node("Margin/DebugRoot/NoLossRow/Officer")
        await click(ui.find_child("BattleOptionButton").get_global_rect().get_center())
        await click(ui.get_node("BattleOptionOverlay").find_child("DebugButton").get_global_rect().get_center())
        await frames()
        var title: Vector2 = panel.get_node("Margin/DebugRoot/TitleBar").get_global_rect().get_center()
        var target: Vector2 = title - panel.position + Vector2(12,285)
        var down := InputEventMouseButton.new()
        down.button_index = MOUSE_BUTTON_LEFT
        down.position = title
        down.global_position = title
        down.pressed = true
        root.push_input(down,true)
        var drag := InputEventMouseMotion.new()
        drag.position = target
        drag.global_position = target
        drag.button_mask = MOUSE_BUTTON_MASK_LEFT
        root.push_input(drag,true)
        down.position = target
        down.global_position = target
        down.pressed = false
        root.push_input(down,true)
        await frames()
        if panel.position.distance_to(Vector2(12,285))>2 or ui.get_node("CommandMenu").visible:
            push_error("Unexpected drag result")
            quit(1)
            return
        if not debug.visible or picker.item_count < 2:
            print("Debug ",debug.visible," choices ",picker.item_count)
            root.get_texture().get_image().save_jpg("user://failed.jpg")
            push_error("Cannot open debugger")
            quit(1)
            return
        await click(picker.get_global_rect().get_center())
        if not picker.get_popup().visible:
            push_error("Officer popup blocked")
            quit(1)
            return
        picker.get_popup().hide()
        await frames()
        var initial := picker.selected
        var points: Array[Vector2] = []
        for marker in current_scene.find_children("*","Node2D",true,false):
            if not marker.is_visible_in_tree() or marker.get_script()!=load("res://scripts/battle/BattlePieceMarker.cs"): continue
            var point: Vector2 = marker.get_global_transform_with_canvas().origin
            if panel.get_global_rect().has_point(point) or not root.get_visible_rect().has_point(point): continue
            points.append(point)
        points.reverse()
        for point in points:
            await click(point)
            if picker.selected!=initial and not picker.text.contains("Worker"): break
        root.get_texture().get_image().save_jpg("user://"+scene.get_file()+".jpg",0.95)
        if not debug.visible or picker.selected==initial or picker.text.contains("Worker") or not ui.get_node("CommandMenu").visible:
            push_error("Map selection failed "+scene)
            quit(1)
            return
        print("OFFICER PASS ",scene," ",picker.text)
        # Leave both the debugger and the selected officer's command card open.
        var back: Button = ui.find_child("DrillBack",true,false)
        await click(back.get_global_rect().get_center())
        if not current_scene or not current_scene.has_node("GameStartMenu") or not current_scene.find_child("SiegeStart",true,false).is_visible_in_tree():
            push_error("Return blocked by debugger "+scene)
            quit(1)
            return
        print("DEBUG RETURN PASS ",scene)
    quit()
