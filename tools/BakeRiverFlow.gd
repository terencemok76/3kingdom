extends SceneTree

# Bake V3 downstream distance once, never search the channels during gameplay.
# Run with --headless --audio-driver Dummy --script res://tools/BakeRiverFlow.gd
# Native V3 pixel centres in upstream-to-mouth order, independent of boat routes.
const YELLOW := [
	167, 362, 172, 362, 179, 356, 186, 356, 197, 362, 201, 367, 201, 373, 204, 378,
	210, 379, 216, 377, 221, 380, 220, 396, 222, 400, 228, 405, 231, 405, 237, 402,
	244, 402, 248, 404, 252, 410, 259, 411, 270, 401, 274, 399, 278, 399, 287, 406,
	295, 406, 302, 410, 314, 411, 318, 413, 322, 420, 333, 422, 336, 420, 337, 414,
	330, 402, 317, 396, 309, 389, 301, 385, 292, 374, 280, 371, 272, 365, 271, 350,
	269, 345, 269, 335, 271, 331, 286, 323, 291, 316, 297, 313, 303, 313, 312, 316,
	332, 314, 343, 321, 353, 324, 362, 324, 368, 327, 377, 327, 390, 318, 402, 319,
	407, 316, 412, 316, 416, 314, 423, 306, 430, 304, 439, 296, 439, 292, 437, 288,
	427, 279, 427, 275, 429, 273, 438, 267, 442, 265, 446, 265, 451, 262, 456, 262,
	460, 260, 477, 260, 485, 256, 498, 240, 509, 230, 516, 218, 520, 214, 523, 208,
	524, 198, 543, 180, 553, 175, 566, 171, 582, 171, 601, 180, 637, 179, 644, 176,
	653, 176, 663, 181, 681, 183, 686, 186, 689, 190, 688, 195, 681, 203, 681, 206,
	673, 223, 664, 231, 662, 235, 663, 244, 669, 253, 668, 261, 657, 278, 657, 287,
	660, 294, 660, 310, 662, 314, 664, 329, 654, 342, 650, 359, 648, 362, 648, 364,
	658, 368, 668, 368, 695, 358, 703, 356, 714, 356, 718, 354, 756, 356, 765, 360,
	792, 360, 808, 355, 829, 355, 833, 353, 839, 344, 849, 337, 861, 324, 869, 319,
	878, 318, 887, 308, 897, 302, 901, 295, 903, 295, 907, 290, 914, 285, 938, 271,
	957, 268, 968, 258, 983, 251,
]

const YANGTZE := [
	314, 664, 321, 670, 322, 674, 319, 679, 318, 689, 312, 699, 312, 717, 310, 722,
	310, 729, 307, 737, 307, 756, 310, 760, 315, 762, 326, 762, 336, 757, 346, 747,
	349, 746, 350, 739, 348, 730, 354, 719, 354, 710, 351, 701, 351, 687, 362, 676,
	372, 669, 374, 655, 382, 651, 388, 641, 395, 638, 411, 638, 425, 633, 445, 634,
	454, 628, 463, 628, 467, 626, 473, 620, 480, 617, 485, 612, 494, 608, 500, 602,
	506, 601, 507, 598, 515, 594, 522, 588, 526, 586, 544, 586, 554, 582, 574, 559,
	579, 549, 585, 543, 592, 540, 618, 539, 634, 534, 640, 534, 646, 537, 663, 537,
	680, 539, 688, 543, 695, 550, 706, 567, 713, 568, 717, 566, 723, 566, 731, 570,
	734, 573, 736, 578, 744, 586, 746, 593, 764, 595, 767, 597, 770, 606, 776, 607,
	792, 592, 807, 586, 811, 582, 814, 574, 819, 568, 823, 559, 831, 555, 839, 555,
	846, 559, 875, 588, 891, 593, 897, 593, 910, 588, 915, 584, 922, 581, 932, 563,
	958, 545, 961, 537, 971, 530, 980, 521, 982, 517, 982, 511, 984, 505, 989, 495,
	997, 486, 1004, 483, 1008, 479, 1014, 476, 1025, 476, 1029, 474, 1037, 474, 1042, 478,
	1045, 484, 1049, 487, 1059, 488, 1065, 485, 1070, 485, 1085, 494, 1097, 493, 1116, 502,
	1118, 505, 1117, 509,
]

func _initialize():
	var field := Image.create_empty(1254, 1254, false, Image.FORMAT_RGBA8)
	for line in [YELLOW, YANGTZE]:
		var path := PackedVector2Array()
		for i in range(0, line.size(), 2):
			path.append(Vector2(line[i] + 0.5, line[i+1] + 0.5))
		bake(field, path)
	var texture := ImageTexture.create_from_image(field)
	var error := ResourceSaver.save(texture, "res://assets/map/river_flow.res", ResourceSaver.FLAG_COMPRESS)
	quit(error)

func bake(field: Image, path: PackedVector2Array):
	var length := 0.0
	for i in range(1, path.size()):
		length += path[i-1].distance_to(path[i])
	var start := 0.0
	var nearest := {}
	for i in range(1, path.size()):
		var a := path[i-1]
		var b := path[i]
		var tangent := a.direction_to(b)
		var bounds := Rect2i(Rect2(a, Vector2.ZERO).expand(b).grow(9))
		for y in range(bounds.position.y, bounds.end.y):
			for x in range(bounds.position.x, bounds.end.x):
				var p := Vector2(x + .5, y + .5)
				var q := Geometry2D.get_closest_point_to_segment(p, a, b)
				var r := p.distance_to(q)
				var key := Vector2i(x, y)
				if r >= nearest.get(key, 8.5):
					continue
				nearest[key] = r
				var s := start + a.distance_to(q)
				var fade := smoothstep(0.0, 10.0, minf(s, length - s))
				var weight := fade * (1.0 - smoothstep(3.5, 7.0, r))
				# RG is arc length in 1/32 px units. B stores signed cross-stream offset.
				var packed := roundi(s * 32.0)
				field.set_pixel(x, y, Color8(packed >> 8, packed & 255,
					clampi(roundi(128.0 + 14.0 * tangent.cross(p - q)), 0, 255), roundi(255 * weight)))
		start += a.distance_to(b)
	print("River length ", length, " px, ", path.size(), " points")
