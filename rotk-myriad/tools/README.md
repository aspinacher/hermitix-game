# tools · 研究与构建工具链

> 落位规范见 docs/04-工程/文件位置规范.md §1.4。python 一律用 DSH 捆绑版（系统 python 缺 PIL）；运行 cwd=rotk-myriad/。

## libretro 模拟器链路（复刻机制 M1）

- libretro_runner.py — 无头批跑+savestate 续跑：`python tools/libretro_runner.py tools/vendor/libretro/fceumm_libretro.dll tools/vendor/nes/tstd2_remake.nes [frames] [--script in.json] [--out 绝对路径] [--shot-every 60]`
- libretro_live.py / libretro_live_client.py — 常驻交互服务（TCP JSON：shot/ram/keys/run/save/load/quit）
- libretro_tools.py — raw2png（0RGB1555）/pngall
- vendor/（gitignore）：核心与 ROM 本地放置，不入库不分发

## ROM 静态研究（引擎 B）

- rom_extract_v3.py — 三扫描器（meta/text/ptr），产物 .rom-research/v3/
- rom_render_meta.py — 六源渲染+blocks 拼图，产物 .rom-research/v4/
- romcheck_palette.py — 调色板核对
- 结论回写 docs/01-总览/调研/ROM解析.md；原始产物留 .rom-research/（gitignore）

## 视觉回归台账

- golden_master.py — Golden Master 基准帧注册+8×8 cell diff：`python tools/golden_master.py save|check <png> <场景名>`（判级 PASS/FAIL/ERROR，台账 screenshots/golden/manifest.json）；机制与首批基准见 docs/01-总览/调研/画面对照原作核验.md §6

## 内容生产

- voice_extract.py — 台词清单提取 → game/data/voice_manifest.json（338 条）
- batch_rename.py — 素材批量重命名

## Godot 素材脚本（.gd，@tool 必须首行）

- tile_set_generator.gd — 由 art-library/sprites/terrain/ 生成 TileSet.tres → game/assets/tilesets/
- atlas_generator.gd — 由 art-library/sprites/characters/*/ 生成 AtlasTexture
- asset_validator.gd — 素材规格校验（配音线将扩展 voice 校验：docs/05-方案/配音素材规划.md）

> 注（2026-11-21）：game/tools/ 重复副本已删除，本目录为唯一家；素材路径口径已随图片治理从 game/assets/ 改为 art-library/。
