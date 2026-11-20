@tool
extends EditorScript

# 正确的 Godot 4 TileSet 生成器（替代 rotk-myriad/tools/tile_set_generator.gd 的有语法错误版本）
# 在项目目录执行: godot --headless --path <game> --script res://tools/make_tileset.gd

const TERRAIN_DIR := "res://assets/sprites/terrain/"
const OUTPUT_PATH := "res://assets/tilesets/terrain.tres"
const TILE_SIZE := Vector2i(128, 128)
const PREFIXES := ["terrain_grass", "terrain_dirt", "terrain_sand", "terrain_rock", "terrain_snow", "terrain_marsh", "terrain_farm", "road_", "river_", "bridge_"]

func _run() -> void:
	var ts := TileSet.new()
	ts.tile_size = TILE_SIZE
	var dir := DirAccess.open(TERRAIN_DIR)
	if dir == null:
		push_error("cannot open " + TERRAIN_DIR)
		return
	var names: Array[String] = []
	for f in dir.get_files():
		var n := String(f)
		if not n.ends_with(".png"):
			continue
		for pre in PREFIXES:
			if n.begins_with(pre):
				names.append(n)
				break
	names.sort()
	for n in names:
		var tex := load(TERRAIN_DIR + n) as Texture2D
		if tex == null:
			continue
		var src := TileSetAtlasSource.new()
		src.texture = tex
		src.texture_region_size = TILE_SIZE
		src.create_tile(Vector2i.ZERO, Vector2i.ZERO)
		var id := ts.add_source(src)
		print("added ", n, " source_id=", id)
	dir.create_for_export = true
	var err := ResourceSaver.save(ts, OUTPUT_PATH)
	print("saved ", OUTPUT_PATH, " err=", err, " tiles=", names.size())
