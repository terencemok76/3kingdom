extends SceneTree

# Run from the project root with Godot --headless --script res://tools/check_portraits.gd
var issues := 0

func check(ok: bool, detail: String) -> void:
    if not ok:
        issues += 1
        push_error(detail)

func _initialize() -> void:
    var names := {}
    for person in JSON.parse_string(FileAccess.get_file_as_string("res://data/person/officer_data.json")).characters:
        names[int(person.id)] = person.name_cn
    var signatures := {}
    for profile in JSON.parse_string(FileAccess.get_file_as_string("res://data/person/officer_portrait_profiles.json")):
        var id := int(profile.charId)
        check(names.get(id) == profile.name and not signatures.has(id), "Invalid profile %d" % id)
        check(not signatures.values().has(profile.signature), "Duplicate design %d" % id)
        signatures[id] = profile.signature
    var ids := {}
    var samples := {64: {}, 96: {}}
    var sheets := ["9b"]
    for index in range(1, 23):
        sheets.append(str(index))
    for sheet in sheets:
        var texture := load("res://assets/portrait/team%s.png" % sheet) as Texture2D
        if texture == null:
            check(false, "Missing sheet " + sheet)
            continue
        var source := texture.get_image()
        if source.is_compressed():
            check(source.decompress() == OK, "Cannot decompress " + sheet)
        var bounds := Rect2i(Vector2i.ZERO, source.get_size())
        var occupied: Array[Rect2i] = []
        for entry in JSON.parse_string(FileAccess.get_file_as_string("res://data/person/person_image_%s.json" % sheet)):
            var id := int(entry.charId)
            var rect := Rect2i(int(entry.x), int(entry.y), int(entry.width), int(entry.height))
            var custom := id >= 451 and id <= 500
            check((names.has(id) or custom) and not ids.has(id), "Unexpected or duplicate ID %d" % id)
            ids[id] = true
            if not rect.has_area() or not bounds.encloses(rect):
                check(false, "Out of bounds %d %s %s" % [id, rect, bounds])
                continue
            check(custom or signatures.has(id), "Missing profile %d" % id)
            check(rect.size.x == rect.size.y, "Non-square portrait %d" % id)
            for other in occupied:
                check(not other.intersects(rect), "Overlapping portrait %d" % id)
            occupied.append(rect)
            for size in samples:
                var thumb := source.get_region(rect)
                thumb.resize(size, size, Image.INTERPOLATE_LANCZOS)
                var fingerprint := thumb.get_data().hex_encode().sha256_text()
                check(not samples[size].has(fingerprint), "Identical thumbnails %s / %d" % [samples[size].get(fingerprint), id])
                samples[size][fingerprint] = id
    check(ids.size() == 500 and names.size() == 450 and signatures.size() == names.size(), "Roster mismatch")
    print("Portrait checks: %d mappings, %d profiles, %d at 64px, %d at 96px, %d issues" % [ids.size(), signatures.size(), samples[64].size(), samples[96].size(), issues])
    quit(1 if issues else 0)
