extends EditorScript

# 素材规范验证工具
# 检查所有素材是否符合 10-美术规范.md

@tool
class_name AssetValidator

const ASSETS_DIR = "res://assets/sprites/"

# 命名规范正则
const NAMING_REGEX = "^(char|terrain|building|effect|ui|prop)_[a-z0-9_]+_(idle|walk|atk|hurt|die|skill|normal|damaged|building|single)_(4dir|8dir|single)_\d+x\d+\.png$"

var errors = []
var warnings = []

func _run():
    errors.clear()
    warnings.clear()
    
    _validate_directory(ASSETS_DIR)
    
    print("=== 验证完成 ===")
    print("错误: " + str(errors.size()))
    print("警告: " + str(warnings.size()))
    
    for err in errors:
        printerr("ERROR: " + err)
    for warn in warnings:
        printw("WARN: " + warn)

func _validate_directory(dir_path):
    var dir = DirAccess.open(dir_path)
    if not dir:
        return
    
    for file in dir.get_files():
        if file.ends_with(".png") or file.ends_with(".tres"):
            _validate_file(dir_path + file)
    
    for subdir in dir.get_directories():
        if not subdir.begins_with("."):
            _validate_directory(dir_path + subdir + "/")

func _validate_file(file_path):
    var file_name = file_path.get_file()
    var regex = RegEx.new(NAMING_REGEX)
    if not regex.search(file_name):
        warnings.append(file_path + ": 文件名不符合命名规范: " + file_name)
    
    if file_path.ends_with(".png"):
        var tex = load(file_path)
        if tex:
            _validate_texture(file_path, tex)

func _validate_texture(path, tex):
    var w = tex.get_width()
    var h = tex.get_height()
    
    if not _is_power_of_two(w) or not _is_power_of_two(h):
        warnings.append(path + ": 尺寸非 2 的幂次方 (" + str(w) + "x" + str(h) + ")")
    
    if tex.get_format() != Image.FORMAT_RGBA8:
        warnings.append(path + ": 非 RGBA8 格式，可能缺少 Alpha 通道")
    
    var expected_sizes = [
        Vector2i(64, 64), Vector2i(96, 96), Vector2i(128, 128),
        Vector2i(128, 192), Vector2i(128, 256), Vector2i(256, 128),
        Vector2i(256, 256), Vector2i(384, 384), Vector2i(1920, 1080)
    ]
    var match = false
    for sz in expected_sizes:
        if w == sz.x and h == sz.y:
            match = true
            break
    if not match and w > 0 and h > 0:
        warnings.append(path + ": 尺寸不在标准规范内 (" + str(w) + "x" + str(h) + ")")

func _is_power_of_two(n):
    return n > 0 and (n & (n - 1)) == 0
