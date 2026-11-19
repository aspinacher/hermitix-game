# Tools 目录说明

本目录包含 Godot 4 项目的美术素材自动化工具脚本。

## 脚本列表

### 1. tile_set_generator.gd
**功能**：根据 assets/sprites/terrain/ 目录下的图片自动生成 TileSet.tres 资源
**用法**：
1. 在 Godot 编辑器中打开项目
2. 点击菜单 Script -> Run Script... 选择此文件
3. 自动在 assets/tilesets/terrain.tres 生成 TileSet
**支持**：基础地形、过渡瓦片、道路、河流、桥梁、自动 16 邻接位掩码

### 2. atlas_generator.gd
**功能**：根据 assets/sprites/characters/*/ 下的 spritesheet 自动生成 AtlasTexture.tres 资源
**用法**：
1. 确保每个角色文件夹下有标准命名的 spritesheet（如 char_liubei_walk_4dir.png）
2. 在 Godot 编辑器中运行此脚本
3. 自动在各角色的 atlases/ 子目录生成单帧 AtlasTexture
**输出**：每帧单独的 .tres 文件，供 AnimationPlayer 直接使用

### 3. asset_validator.gd
**功能**：全量扫描 assets/sprites/ 目录，验证素材是否符合 10-美术规范.md
**检查项**：
- 文件名命名规范（正则匹配）
- 图片尺寸是否为标准规格
- 是否为 2 的幂次方（推荐）
- 是否包含 Alpha 通道 (RGBA8)
**用法**：在 Godot 编辑器中运行，查看输出日志的错误/警告

### 4. batch_rename.py (Python)
**功能**：将旧命名规范的素材批量重命名为新规范
**用法**：
python tools/batch_rename.py game/assets/sprites
**支持**：自动匹配 30+ 种旧命名模式，转换为标准命名

### 5. import_presets.cfg
**功能：Godot 4 导入预设配置，按文件名前缀自动应用不同导入参数
**应用方式**：
1. 复制到项目根目录的 .godot/import_presets.cfg
2. 或在 Project Settings -> Editor -> Import Presets 中手动添加
**分类**：
- char_* / effect_*：无损、无滤波、无 mipmap
- terrain_*：可平铺、无滤波
- building_* / prop_*：无滤波、无 mipmap
- ui_*：允许滤波、有损压缩 (quality 0.85)
- bg_*：允许滤波、mipmap、有损压缩 (quality 0.9)

## 标准化目录结构

生成的素材应遵循以下结构：
game/assets/
├── sprites/
│   ├── characters/
│   │   ├── liubei/
│   │   │   ├── char_liubei_idle_4dir_128x128.png
│   │   │   ├── char_liubei_walk_4dir_128x128.png
│   │   │   ├── char_liubei_atk_4dir_128x128.png
│   │   │   ├── char_liubei_hurt_4dir_128x128.png
│   │   │   ├── char_liubei_die_4dir_128x128.png
│   │   │   ├── char_liubei_portrait_256x256.png
│   │   │   └── atlases/
│   │   └── ...
│   ├── buildings/
│   ├── terrain/
│   ├── effects/
│   ├── props/
│   └── ui/
├── sprites-pixel/
├── tilesets/
├── audio/
│   ├── sfx/
│   ├── music/
│   └── voice/
└── fonts/

## 配套文档

- ../docs/10-美术规范.md - 核心规范文档
- ../docs/11-2.5D素材生成Prompt列表.md - 完整的 AI 生成 Prompt 列表

## 使用流程建议

1. 生成素材：参考 11-2.5D素材生成Prompt列表.md 批量生成
2. 落盘整理：按标准目录结构放置，文件名符合命名规范
3. 运行验证：在 Godot 编辑器运行 asset_validator.gd 检查合规性
4. 生成资源：运行 tile_set_generator.gd 生成 TileSet，运行 atlas_generator.gd 生成角色 Atlas
5. 导入预设：应用 import_presets.cfg 确保导入参数正确
6. 提交版控：将生成的 .tres 资源文件一并提交 Git

---

维护：技术美术 | 版本同步更新于 2026-11-20
