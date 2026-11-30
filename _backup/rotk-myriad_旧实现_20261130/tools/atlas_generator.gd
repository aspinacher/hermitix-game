extends EditorScript

# 角色动画 Atlas 自动生成工具
# 根据 assets/sprites/characters/*/ 下的 spritesheet 自动生成 TextureAtlas

@tool
class_name AtlasGenerator

const CHAR_DIR = "res://assets/sprites/characters/"
const OUTPUT_DIR = "res://assets/sprites/characters/"

const ANIMATIONS = [
    ["idle_4dir", 6, Vector2i(128, 128)],
    ["walk_4dir", 8, Vector2i(128, 128)],
    ["atk_4dir", 6, Vector2i(128, 128)],
    ["hurt_4dir", 3, Vector2i(128, 128)],
    ["die_4dir", 6, Vector2i(128, 128)],
    ["portrait", 1, Vector2i(256, 256)],
]

func _run():
    var dir = DirAccess.open(CHAR_DIR)
    if not dir:
        printerr("无法打开角色目录")
        return
    
    for char_folder in dir.get_directories():
        if char_folder.begins_with("."):
            continue
        
        var char_path = CHAR_DIR + char_folder + "/"
        var char_dir = DirAccess.open(char_path)
        if not char_dir:
            continue
        
        print("处理角色: " + char_folder)
        
        for anim_data in ANIMATIONS:
            var suffix = anim_data[0]
            var frames = anim_data[1]
            var frame_size = anim_data[2]
            
            var file_name = "char_" + char_folder + "_" + suffix + ".png"
            var file_path = char_path + file_name
            
            if not ResourceLoader.exists(file_path):
                continue
            
            var tex = load(file_path)
            if not tex:
                continue
            
            _create_atlas_resource(char_folder, suffix, tex, frames, frame_size)
    
    print("所有角色 Atlas 生成完成")

func _create_atlas_resource(char_name, anim_name, texture, frame_count, frame_size):
    var atlas_dir = OUTPUT_DIR + char_name + "/atlases/"
    var dir = DirAccess.open(atlas_dir)
    if not dir:
        DirAccess.make_dir_recursive_absolute(atlas_dir)
    
    var directions = ["S", "SE", "E", "NE"]
    
    for dir_idx, dir_name in enumerate(directions):
        for frame_idx in range(frame_count):
            var atlas_tex = AtlasTexture.new()
            atlas_tex.atlas = texture
            atlas_tex.region = Rect2(
                frame_idx * frame_size.x,
                dir_idx * frame_size.y,
                frame_size.x,
                frame_size.y
            )
            
            var out_name = "char_" + char_name + "_" + anim_name + "_" + dir_name + "_" + str(frame_idx).pad_zeros(2) + ".tres"
            var out_path = atlas_dir + out_name
            ResourceSaver.save(atlas_tex, out_path)
