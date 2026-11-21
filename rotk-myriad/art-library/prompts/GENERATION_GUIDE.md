# 2.5D 素材批量生成指南 - TunShiTianDi

> 版本：v1.0 | 更新：2026-11-20
> 本指南说明如何使用 batch_prompts/ 目录下的 Prompt 进行批量图像生成

---

## Prompt 文件总览

| 批次 | 文件前缀 | 数量 | 优先级 | 预估生成时间 |
|------|----------|------|--------|--------------|
| 1 | terrain_prompts | 98 | 最高 | ~2-3 小时 |
| 2 | building_prompts | 25 | 高 | ~1 小时 |
| 3 | character_animations_shu_core | 30 | 高 | ~2 小时 |
| 4 | character_animations_wei_wu_other | 84 | 中 | ~4-5 小时 |
| 5 | effects_ui_backgrounds | 71 | 中 | ~3 小时 |
| 6 | generic_units_prompts_instantiated | 128 | 低 | ~6-8 小时 |
| 总计 | | 436 | | ~18-22 小时 |

---

## 推荐生成工具与配置

### 方案 A：ComfyUI（推荐，最高效）
优势：原生支持批量、可视化工作流、断点续传、参数精确控制

工作流建议：
1. 使用 SDXL 或 FLUX.1 模型（推荐 FLUX.1-dev 透明背景效果最好）
2. 加载 batch_prompts/*.csv 作为输入
3. 关键节点设置：
   - KSampler: steps=30, cfg=7, sampler=euler_ancestral, scheduler=karras
   - VAE Decode: 确保输出 RGBA
   - SaveImage: filename_prefix 使用 CSV 中的 filename 列
   - Resolution: 128x128 (base), 256x256 (portrait), 1920x1080 (backgrounds)

### 方案 B：Stable Diffusion WebUI (A1111/Forge)
优势：界面友好、脚本生态丰富

推荐扩展：
- Batch Processing from CSV
- Transparent Background (rembg 集成)
- Regional Prompter (可选)

参数设置：
- Sampling Method: DPM++ 2M Karras
- Steps: 30
- CFG Scale: 7
- Width/Height: 128x128 (按需调整)
- Negative Prompt: 使用 MASTER_INDEX.json 中的统一 negative prompt

### 方案 C：Midjourney（手动/半自动）
优势：美术质量最高、风格一致性好
缺点：无 API、需手动复制、不支持透明背景（需后处理）

### 方案 D：FLUX.1 / SD3.5 本地推理（Python 脚本）
适合：有 GPU、想完全自动化

---

## 输出落盘规范（关键！）

生成后必须按以下结构放置，文件名严格保持 CSV 中的 filename：

game/assets/sprites/
├── terrain/
│   ├── grass_01.png, grass_02.png, grass_03.png
│   ├── dirt_01.png, dirt_02.png, dirt_03.png
│   ├── transitions/
│   ├── roads/
│   ├── rivers/
│   └── bridges/
├── buildings/
├── props/
├── characters/
│   ├── liubei/
│   │   ├── char_liubei_idle_4dir_128x128.png
│   │   ├── char_liubei_walk_4dir_128x128.png
│   │   ├── char_liubei_atk_4dir_128x128.png
│   │   ├── char_liubei_hurt_4dir_128x128.png
│   │   ├── char_liubei_die_4dir_128x128.png
│   │   ├── char_liubei_portrait_256x256.png
│   │   └── atlases/
│   └── ... (19 武将)
├── effects/
│   ├── skills/
│   ├── combat/
│   └── ambient/
├── ui/
│   ├── resources/
│   ├── units/
│   ├── tech/
│   ├── frames/
│   └── buttons/
└── backgrounds/

---

## 生成后验收清单（每批次必检）

| 检查项 | 标准 | 工具/方法 |
|--------|------|-----------|
| 文件名 | 与 CSV 完全一致 | ls 对比 |
| 透明背景 | 无白边、无灰底、Alpha 干净 | PS/查看器检查 Alpha 通道 |
| 尺寸 | 符合规范表 | identify -format "%w %h %f" *.png |
| 瓦片无缝 | 2x2 平铺无缝隙 | Godot TileMap 预览 |
| 角色方向一致 | 4向光影/比例/风格一致 | 并排对比 |
| 色板合规 | 主色/阴影/高光在色板范围 | 吸管抽检 ±15 容差 |
| Spritesheet 排布 | S→SE→E→NE，等间距 | 网格叠加检查 |

---

## Godot 端后续流程（生成完成后）

1. 运行素材验证: tools/asset_validator.gd
2. 生成 TileSet: tools/tile_set_generator.gd
3. 生成角色 Atlas: tools/atlas_generator.gd
4. 应用导入预设: 复制 tools/import_presets.cfg 到 .godot/
5. 提交版本控制

---

## 常见问题与解决

| 问题 | 解决方案 |
|------|----------|
| 生成图有白边/灰底 | 加强 negative prompt，后处理用 rembg，换 FLUX.1-dev |
| Spritesheet 帧不对齐 | prompt 加 "perfect grid alignment"，后处理脚本切割对齐 |
| 方向光影不一致 | 使用 --cref 保持一致性，训练 LoRA，手动修正关键帧 |
| 瓦片拼接有缝 | prompt 强调 "pixel-perfect seamless"，后处理脚本修正边缘 |
| 角色比例失调 | 先生成 512x512 再缩放，使用 Hires. Fix |

---

*按优先级 1→6 顺序推进，地形优先解锁地图编辑器。*