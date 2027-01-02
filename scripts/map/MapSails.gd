extends Node2D

# Waterline centre paths in native china_map_v3 pixels. Keep bends linear:
# interpolating a spline between banks can cut across the inside of a bend.
const LANES := [
    [543,586, 547.5,585.5, 551.5,584.5, 555.5,581.5, 559.5,578.5,
     562.5,574.5, 564.5,570.5, 568.5,566.5, 571.5,562.5, 574.5,558.5,
     577.5,554.5, 579,550, 582.5,546.5, 586.2,543.4, 589.6,541.47,
     594.5,540.55, 598.5,540.5, 602.5,540.5, 606.5,540.5, 610.5,540.5,
     614.5,539.5, 618.5,539.5, 621.5,538.5],
    [1007.5,481.5, 1009.5,479.5, 1013.5,477.5, 1017.5,476.5,
     1021.5,476.5, 1025.5,476.5, 1029.5,475.5, 1033.5,474.5,
     1037.5,474.5, 1041.5,477.5, 1044.5,481.5, 1046.5,485.5,
     1051,487.9, 1055,488.48, 1059,488.4, 1062.5,487.5, 1066.5,485.5, 1069,485],
    [1107,310, 1098,321, 1088,349, 1092,372, 1107,404, 1113,430, 1116,452],
    [1120,670, 1094,719, 1080,756, 1052,791, 1030,828, 1000,865, 957,904, 877,942, 789,976]
]
const SPEED := [3.3, 2.8, 4.4, 5.2]
const PHASE := [0.46, 0.35, 0.14, 0.47]
const INK := Color("35271f")
var elapsed := 0.0
var paths: Array[Curve2D] = []

func _ready() -> void:
    for lane in LANES:
        var path := Curve2D.new()
        path.bake_interval = 0.35
        for i in range(0, lane.size(), 2):
            path.add_point(Vector2(lane[i], lane[i+1]))
        paths.append(path)

func _process(delta: float) -> void:
    if is_visible_in_tree():
        elapsed += delta
        queue_redraw()

func _draw() -> void:
    for i in paths.size():
        var path := paths[i]
        var length := path.get_baked_length()
        var river := i < 2
        var half := 4.5 if river else 10.0
        var duration: float = (length - 2.0 * half) / SPEED[i]
        var trip: float = (elapsed + PHASE[i] * duration) / (duration + 4.0)
        var t := fmod(trip, 1.0) * (duration + 4.0) / duration
        if t >= 1.0:
            continue
        var forward := (int(trip) + i) % 2 == 0
        var distance := lerpf(half, length - half, t if forward else 1.0 - t)
        var fade := smoothstep(0.0, 2.4, duration * minf(t, 1.0 - t))
        draw_boat(path, distance, half, 1.0 if forward else -1.0, fade, i)

func draw_boat(path: Curve2D, d: float, half: float, direction: float, fade: float, index: int) -> void:
    var river := index < 2
    var keel := PackedVector2Array()
    var foam := PackedVector2Array()
    # Sample the stern, bow and wake along the channel, never across a corner.
    for j in range(-8, 9):
        keel.append(path.sample_baked(d + direction * half * j / 8.0))
    for j in 13:
        foam.append(path.sample_baked(d - direction * half * (1.0 + j * 0.10)))
    draw_polyline(foam, Color(0.84, 0.91, 0.84, fade * 0.46), 0.8, true)
    var center := keel[8]
    var heading := (keel[16] - keel[0]).normalized()
    if not river:
        for side in [-1.0, 1.0]:
            var trail := PackedVector2Array()
            for j in 12:
                trail.append(foam[j] + heading.orthogonal() * side * (1.2 + j * 0.31))
            draw_polyline(trail, Color(0.78, 0.88, 0.82, fade * 0.28), 0.85, true)
    if not river:
        var hull := PackedVector2Array()
        for j in keel.size():
            var beam := 3.15 * sin(PI * (j + 1) / 18.0)
            hull.append(keel[j] + heading.orthogonal() * beam)
            hull.insert(0, keel[j] - heading.orthogonal() * beam)
        draw_colored_polygon(hull, Color("864826", fade))
        hull.append(hull[0])
        draw_polyline(hull, Color(INK, fade), 1.2, true)
    draw_polyline(keel, Color(INK, fade), 1.3 if river else 2.0, true)
    var rail := PackedVector2Array()
    for j in keel.size():
        var height := 1.0 + pow(absf(j - 8.0) / 8.0, 3.0) * 1.55
        rail.append(keel[j] + Vector2.UP * height * half / 7.0)
    draw_polyline(rail, Color("774224", fade), 1.25 if river else 2.6, true)
    draw_polyline(rail, Color("e4b573", fade * 0.88), 0.65, true)
    var wind := sin(elapsed * 1.66 + index * 2.1)
    # Hold the tack through north-south bends instead of flipping the rig.
    var mirror := -direction if index == 3 else direction
    var size := 0.76 if river else 1.0
    var base := center + Vector2.UP * size * (1.6 + wind * 0.25)
    draw_set_transform(base, wind * 0.045, Vector2(mirror * size, size))
    if not river:
        sail(Vector2(heading.x * mirror * 6.0, heading.y * 6.0), 0.67, fade, Color("e5bd83"))
    sail(Vector2(-1.6, 0), 1.0, fade, Color("fff0c6") if index != 3 else Color("dfa566"))
    draw_set_transform(Vector2.ZERO)

func sail(foot: Vector2, scale_factor: float, fade: float, cloth: Color) -> void:
    var mast := foot + Vector2(0, -15) * scale_factor
    draw_line(foot, mast, Color(INK, fade), 1.0, true)
    var canvas := PackedVector2Array()
    for p in [Vector2(-3,-11), Vector2(2,-14), Vector2(4,-10),
              Vector2(4.6,-4), Vector2(-4,-1), Vector2(-2,-6)]:
        canvas.append(foot + p * scale_factor)
    draw_colored_polygon(canvas, Color(cloth, fade))
    canvas.append(canvas[0])
    draw_polyline(canvas, Color(INK, 0.83 * fade), 0.85, true)
    for j in range(1, 4):
        var u := j / 4.0
        draw_line(canvas[0].lerp(canvas[4], u), canvas[1].lerp(canvas[3], u),
            Color("825437", 0.75 * fade), 0.65, true)
