extends SceneTree

# Run with Godot --headless --script res://tools/check_officer_gallery.gd
var failures := 0

func verify(ok: bool, message: String) -> void:
    if not ok:
        failures += 1
        push_error(message)
    else:
        print("PASS ", message)

func _initialize() -> void:
    run.call_deferred()

func click(at: Vector2) -> void:
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = at
        event.global_position = at
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)
        await process_frame

func run() -> void:
    var main = load("res://scenes/main/Main.tscn").instantiate()
    root.add_child(main)
    current_scene = main
    await process_frame
    await process_frame
    var menu = main.get_node("GameStartMenu/Root")
    var button = menu.find_child("GalleryButton", true, false)
    var chinese = button.text == "武將圖鑑"
    verify(chinese or button.text == "Officer Gallery", "localized entry")
    await click(button.get_global_rect().get_center())
    await process_frame
    var gallery = menu.get_node_or_null("OfficerGallery")
    if gallery == null:
        push_error("Cannot open gallery")
        quit(1)
        return
    var toolbar = gallery.get_node("Layout/Toolbar")
    var info = gallery.get_node("Layout/Body/Detail/Info")
    var list: ItemList = gallery.get_node("Layout/Body/Portraits")
    var search = toolbar.get_node("Search")
    var title = info.get_node("OfficerName")
    var picture = info.get_node("Portrait")
    print("LAYOUT ", gallery.get_global_rect(), " list ", list.get_global_rect(), " detail ", picture.get_global_rect())
    verify(menu.get_global_rect().encloses(gallery.get_global_rect()) and picture.size.y >= 200, "gallery fits viewport")
    verify(list.item_count == 450 and list.get_item_text(0) == ("劉備" if chinese else "Liu Bei"), "450 officers with visible names")
    var roster = JSON.parse_string(FileAccess.get_file_as_string("res://data/person/officer_data.json")).characters
    var named := 0
    for index in range(list.item_count):
        var entry = roster[index]
        if list.get_item_text(index) == (entry.name_cn if chinese else entry.name) and list.get_item_icon(index) != null:
            named += 1
    verify(named == 450, "all names and icons match roster")
    await click(list.global_position + list.get_item_rect(1).get_center())
    verify(title.text == list.get_item_text(1) and picture.texture == list.get_item_icon(1), "click portrait updates name and art")
    await click(info.get_node("Navigation/Next").get_global_rect().get_center())
    verify(title.text == list.get_item_text(2) and picture.texture == list.get_item_icon(2), "next officer")
    await click(info.get_node("Navigation/Previous").get_global_rect().get_center())
    verify(title.text == list.get_item_text(1) and picture.texture == list.get_item_icon(1), "previous officer")
    verify(info.get_node("Subtitle").text.contains("Guan Yu" if chinese else "關羽"), "alternate name")
    if chinese:
        verify(info.get_node("Reference").text.contains("丹鳳眼"), "portrait description")
    for term in ["關", "Guan Yu", "450", "zzz-no-match", ""]:
        search.text = term
        search.text_changed.emit(term)
        await process_frame
        if term == "關":
            verify(list.item_count > 1, "Chinese name filter")
        elif term == "Guan Yu":
            verify(list.item_count == 1 and info.get_node("Subtitle").text.begins_with("#002"), "English name filter")
        elif term == "450":
            verify(list.item_count == 1 and info.get_node("Subtitle").text.begins_with("#450"), "ID filter")
        elif term != "":
            verify(list.item_count == 0 and picture.texture == null, "no stale detail")
    var ranges = toolbar.get_node("Range")
    ranges.select(2)
    ranges.item_selected.emit(2)
    verify(list.item_count == 238, "range filter")
    var sizes = toolbar.get_node("Size")
    sizes.select(2)
    sizes.item_selected.emit(2)
    verify(list.fixed_icon_size == Vector2i(160, 160), "large thumbnails")
    toolbar.get_node("HideNames").button_pressed = true
    verify(title.text == "?" and list.get_item_text(0) == "?", "names hidden by request")
    info.get_node("Reveal").pressed.emit()
    verify(title.text == ("袁譚" if chinese else "Yuan Tan"), "reveal name")
    toolbar.get_node("Shuffle").pressed.emit()
    toolbar.get_node("Shuffle").pressed.emit()
    toolbar.get_node("HideNames").button_pressed = false
    verify(title.text == ("袁譚" if chinese else "Yuan Tan"), "restore order")
    await click(toolbar.get_node("Back").get_global_rect().get_center())
    verify(button.is_visible_in_tree(), "back to menu")
    await click(button.get_global_rect().get_center())
    await process_frame
    var reopened = menu.get_node("OfficerGallery/Layout/Body/Portraits")
    verify(reopened.item_count == 450 and reopened.get_item_text(0) != "?", "reopening shows names")
    var escape := InputEventKey.new()
    escape.keycode = KEY_ESCAPE
    escape.pressed = true
    root.push_input(escape, true)
    await process_frame
    verify(button.is_visible_in_tree(), "escape to menu")
    print("GALLERY failures ", failures)
    quit(1 if failures else 0)
