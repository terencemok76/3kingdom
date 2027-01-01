# Compatibility entry point for the original single-map bake commands.
extends "res://tools/BakeWestFields.gd"

func _initialize() -> void:
    var args := OS.get_cmdline_user_args()
    if not "--write-ferry-nw" in args and not "--write-luoyang-nw" in args:
        quit(1)
        return
    var slot := "02_Ferry" if "--write-ferry-nw" in args else "01_Default"
    quit(0 if bake("Luoyang.tscn", BASE+"09_Luoyang/field/"+slot+"/") else 1)
