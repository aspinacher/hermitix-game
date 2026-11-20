@tool
extends EditorScript

# TileSet 自动生成工具
# 使用方法：在 Godot 编辑器中运行此脚本，会根据 assets/sprites/terrain/ 下的图片自动生成 TileSet.tres

@tool
class_name TileSetGenerator

const TERRAIN_DIR = "res://assets/sprites/terrain/"
const OUTPUT_PATH = "res://assets/tilesets/terrain.tres"
const TILE_SIZE = Vector2i(128, 128)

const TERRAIN_TYPES = [
    ["grass", "terrain_grass", true],
    ["dirt", "terrain_dirt", true],
    ["sand", "terrain_sand", true],
    ["rock", "terrain_rock", true],
    ["snow", "terrain_snow", true],
    ["marsh", "terrain_marsh", true],
    ["farm", "terrain_farm", true],
    ["road", "road_", false],
    ["river", "river_", true],
    ["bridge", "bridge_", false],
]

func _run():
    var dir = DirAccess.open(TERRAIN_DIR)
    if not dir:
        printerr("无法打开目录: " + TERRAIN_DIR)
        return
    
    var tileset = TileSet.new()
    tileset.tile_size = TILE_SIZE
    
    var terrain_set = TileSetTerrainSet.new()
    tileset.add_terrain_set(terrain_set)
    
    var terrain_id = 0
    var texture_cache = {}
    
    for terrain_data in TERRAIN_TYPES:
        var name = terrain_data[0]
        var prefix = terrain_data[1]
        var needs_transition = terrain_data[2]
        
        var base_files = []
        for file in dir.get_files():
            if file.begins_with(prefix) and file.ends_with(".png") and not file.contains("_to_"):
                base_files.append(file)
        
        if base_files.is_empty():
            print("未找到基础纹理: " + prefix)
            continue
        
        for variant_idx, base_file in enumerate(base_files):
            var tex = load(TERRAIN_DIR + base_file)
            if not tex:
                continue
            
            texture_cache[base_file] = tex
            
            var terrain = TileSetTerrain.new()
            terrain.name = name + "_" + str(variant_idx + 1)
            terrain_set.add_terrain(terrain)
            
            var atlas_coords = tileset.create_atlas_tile(tex)
            tileset.atlas_tile_set_terrain(atlas_coords, terrain_id, 255)
            
            if needs_transition:
                _add_transition_tiles(tileset, terrain_id, prefix, tex, texture_cache)
            
            terrain_id += 1
    
    var saver = ResourceSaver.new()
    saver.save(tileset, OUTPUT_PATH)
    print("TileSet 已生成: " + OUTPUT_PATH + "，共 " + str(terrain_id) + " 个地形")

func _add_transition_tiles(tileset, terrain_id, prefix, base_tex, texture_cache):
    var dir = DirAccess.open(TERRAIN_DIR)
    var transition_files = []
    for file in dir.get_files():
        if file.begins_with(prefix + "_to_") and file.ends_with(".png"):
            transition_files.append(file)
    
    for trans_file in transition_files:
        var tex = load(TERRAIN_DIR + trans_file)
        if not tex:
            continue
        
        var dir_suffix = trans_file.get_extension().get_basename().split("_")[-1]
        var bitmask = _dir_to_bitmask(dir_suffix)
        
        var atlas_coords = tileset.create_atlas_tile(tex)
        tileset.atlas_tile_set_terrain(atlas_coords, terrain_id, bitmask)

func _dir_to_bitmask(dir_str):
    var mapping = {
        "n": 1,
        "ne": 2,
        "e": 4,
        "se": 8,
        "s": 16,
        "sw": 32,
        "w": 64,
        "nw": 128,
    }
    return mapping.get(dir_str.to_lower(), 255)
