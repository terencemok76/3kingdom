extends Node2D

# Map-space control points. Each flock disappears before changing flight paths.
const INLAND := [
    [Vector2(292, 186), Vector2(435, 102), Vector2(538, 186), Vector2(698, 135)],
    [Vector2(681, 415), Vector2(584, 374), Vector2(469, 470), Vector2(320, 408)]
]
const COAST := [
    [Vector2(1150, 475), Vector2(1105, 422), Vector2(1118, 389), Vector2(1040, 338)],
    [Vector2(984, 226), Vector2(1034, 189), Vector2(1060, 264), Vector2(1158, 232)]
]
const FORMATION := [Vector2.ZERO, Vector2(-22, -14), Vector2(-32, 15)]
var elapsed := 0.0

func _process(delta: float) -> void:
    if is_visible_in_tree():
        elapsed += delta
        queue_redraw()

func _draw() -> void:
    flock(INLAND, elapsed + 6.0, 29.0, 23.0, 3, Color("30281d"))
    flock(COAST, elapsed + 3.8, 21.0, 15.0, 2, Color("f8edd0"))
    draw_set_transform(Vector2.ZERO)

func flock(paths: Array, clock: float, period: float, duration: float, count: int, ink: Color) -> void:
    var t := fmod(clock, period) / duration
    if t >= 1.0:
        return
    var path: Array = paths[int(clock / period) % paths.size()]
    var start: Vector2 = path[0]
    var center := start.bezier_interpolate(path[1], path[2], path[3], t)
    var heading := start.bezier_derivative(path[1], path[2], path[3], t).angle()
    var opacity := smoothstep(0.0, 0.1, minf(t, 1.0 - t))
    for i in count:
        var phase := elapsed + 0.31 * i
        var offset: Vector2 = FORMATION[i] + Vector2(1.6 * sin(phase), 2.5 * sin(phase * 1.32 + i))
        var beat := phase * (10.8 + i * 0.37)
        var effort := smoothstep(-0.45, 0.28, sin(phase * 1.5))
        var lift := sin(beat) * effort
        var bank := 0.13 * sin(phase * 1.6)
        var pos := center + offset.rotated(heading) + Vector2(0, -0.65 * lift)
        var size := 1.0 - 0.085 * i
        draw_set_transform(pos, heading + 0.07 * cos(phase), Vector2.ONE * size)
        var color := Color(ink, opacity * (0.93 - 0.07 * i))
        # Tapered primaries fold back on the upstroke, then extend into a glide.
        for side in [-1.0, 1.0]:
            var span: float = side * (8.9 - 3.3 * lift * lift + side * bank * 7.0)
            var wrist := Vector2(1.25 + 0.62 * lift, span * 0.48)
            var tip := Vector2(-3.2 - 1.65 * lift, span)
            var edge := PackedVector2Array([Vector2(1.35, 0), wrist, tip,
                wrist - Vector2(1.65, side * 0.65), Vector2(-1.55, 0)])
            draw_colored_polygon(edge, color)
            draw_polyline(PackedVector2Array([Vector2(0.55, 0), wrist, tip]), Color(ink, color.a * 0.64), 0.8, true)
        draw_line(Vector2(-3.0, 0), Vector2(3.5, 0), color, 1.65, true)
        draw_colored_polygon(PackedVector2Array([Vector2(-1, 0), Vector2(-4.5, -1.65),
            Vector2(-4, 0), Vector2(-4.5, 1.65)]), color)
