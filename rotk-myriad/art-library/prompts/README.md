# Batch Prompts 目录

本目录包含 TunShiTianDi 项目所有 2.5D 美术素材的 AI 生成 Prompt，按批次整理，共 **308 个 Prompt**。

## 文件列表

| 批次 | 文件 | 数量 | 优先级 | 说明 |
|------|------|------|--------|------|
| 1 | terrain_prompts.* | 98 | ⭐⭐⭐ 最高 | 地形瓦片、过渡、道路、河流、桥梁 |
| 2 | building_prompts.* | 25 | ⭐⭐⭐ 高 | 建筑、装饰物 |
| 3 | character_animations_shu_core.* | 30 | ⭐⭐⭐ 高 | 蜀汉核心 5 将 |
| 4 | character_animations_wei_wu_other.* | 84 | ⭐⭐ 中 | 曹魏/东吴/群雄 14 将 |
| 5 | effects_ui_backgrounds.* | 71 | ⭐⭐ 中 | 特效、UI、背景图 |
| 6 | generic_units_prompts.* | 待生成 | ⭐ 低 | 8 类通用兵种 |

**总计：308 个 Prompt**

## 格式说明

每个批次提供三种格式：
- **.json** - 结构化数据，便于程序化处理
- **.txt** - 人类可读，便于复制粘贴到图像生成工具
- **.csv** - 表格格式，便于 Excel/Notion 管理进度

## 使用建议

1. **按优先级顺序生成**：地形 → 建筑 → 核心武将 → 其他武将 → 特效/UI → 通用兵种
2. **批量工具推荐**：
   - ComfyUI: 使用 CSV 导入，配合批量节点
   - Stable Diffusion WebUI: 使用 txt 文件，脚本逐行生成
   - Midjourney: 手动复制 txt 中的 prompt
3. **输出命名**：严格按照文件名规范（见 `10-美术规范.md` 第 4 节）
4. **验收标准**：生成后运行 `tools/asset_validator.gd` 检查

## 统一参数

- **投影**：2.5D Isometric 2:1
- **光源**：左上 45°
- **基础帧**：128×128
- **立绘**：256×256
- **方向**：4 向 (S, SE, E, NE)
- **背景**：透明
- **风格**：手绘三国策略游戏

## Negative Prompt (所有生成必加)

见 `MASTER_INDEX.json` 的 `specs.negativePrompt` 字段。

## 输出目录结构

生成的素材请按以下结构落盘：

```
game/assets/
├── sprites/
│   ├── terrain/           # 98 文件
│   ├── buildings/         # 22 文件
│   ├── props/             # 8 文件
│   ├── characters/        # 19 武将 × 6 文件 = 114 文件
│   ├── effects/
│   │   ├── skills/        # 10 文件
│   │   ├── combat/        # 8 文件
│   │   └── ambient/       # 7 文件
│   └── ui/
│       ├── resources/     # 6 文件
│       ├── units/         # 8 文件
│       ├── tech/          # 12 文件
│       ├── frames/        # 6 文件
│       └── buttons/       # 6 文件
└── backgrounds/           # 8 文件
```

---

*生成日期：2026-11-20 | 维护：技术美术*
