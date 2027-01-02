extends Node2D

# Each brushstroke travels in map coordinates, below birds and all gameplay layers.
const CLOUDS := preload("res://assets/map/ink_clouds.png")
const BRUSHES := [
    Rect2(0, 48, 1536, 272),
    Rect2(80, 382, 1456, 256),
    Rect2(48, 706, 1280, 240)
]
@export_range(0.0, 1.0) var opacity := 0.32
var elapsed := 0.0

func _ready() -> void:
    texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS

func _process(delta: float) -> void:
    if is_visible_in_tree():
        elapsed += delta
        queue_redraw()

func _draw() -> void:
    # Leave the densely labelled central plains clear.
    drift(1, Vector2(393, 130), Vector2(798, 114), 244, 83, 0.28)
    drift(2, Vector2(191, 305), Vector2(385, 285), 197, 62, 0.64)
    drift(0, Vector2(475, 242), Vector2(699, 263), 178, 57, 0.42)
    drift(1, Vector2(322, 504), Vector2(693, 523), 213, 72, 0.75)
    drift(2, Vector2(1012, 347), Vector2(1130, 329), 150, 46, 0.37)
    drift(0, Vector2(406, 708), Vector2(640, 675), 205, 65, 0.06)
    drift(1, Vector2(809, 690), Vector2(1050, 656), 168, 59, 0.52)
    drift(2, Vector2(639, 968), Vector2(983, 934), 234, 79, 0.86)

func drift(brush: int, start: Vector2, finish: Vector2, width: float, seconds: float, phase: float) -> void:
    var t := fposmod(elapsed / seconds + phase, 1.0)
    var fade := smoothstep(0.0, 0.19, minf(t, 1.0 - t))
    var center := start.lerp(finish, t)
    center.y += 6.0 * sin(TAU * (t + phase))
    var src: Rect2 = BRUSHES[brush]
    var size := src.size * (width / src.size.x)
    var tint := Color(1.0, 0.94, 0.81, opacity * fade)
    draw_texture_rect_region(CLOUDS, Rect2(center - size * 0.5, size), src, tint)
