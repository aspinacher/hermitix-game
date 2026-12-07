# ROM 提取脚本集

从 FC《吞食天地2 诸葛孔明传》ROM 及已存档数据表中提取全量复刻数据。

## 脚本清单

| 脚本 | 用途 | 输入 | 输出 |
|---|---|---|---|
| `map_extract.py` | 地图 tile + attr 提取 | 地图编号 + 数据表 | tile grid JSON + 像素参考图 |
| `sprite_extract.py` | 角色 sprite 提取 | CHR ROM + OAM 模式 | 四向 sprite sheet |
| `event_extract.py` | 事件脚本提取 | event-records.csv | 事件 JSON |
| `text_extract.py` | 文本提取 | text-records.csv | 对话文本 JSON |
| `battle_extract.py` | 战斗数据提取 | 数据表 | 战斗编制 JSON |
| `item_extract.py` | 道具数据提取 | 数据表 | 道具 JSON |
| `validate.py` | 一致性校验 | 提取结果 + Mesen 截图 | 差异报告 |
| `build_all.py` | 全量提取入口 | ROM + 数据表 | rom_extracted/ 完整目录 |
| `stitch.py` | 多帧 NT 缝合 | Mesen sN/ 帧目录 | 绝对 tile 网格 CSV |
| `grid_to_map.py` | 网格 → 地图 JSON | stitch CSV | maps/*.json |
| `tile_render.py` | CHR → 瓦片 PNG | chr.bin + tile-table + pal | assets/tiles/fc/*.png |
| `semantics.py` | 连通域布局 spawn/exits | 地图 JSON | 带 spawn/exits 的地图 JSON |

## 数据源

- ROM 原始文件：`research/tunshi-fc/rom_capture.nes`
- 数据表：`research/tunshi-fc/数据表/`（map-grid / blocks-128B / tile-table / attr-table / event-records / text-records 等）
- 运行态真值：`tools/mesen_capture/`（Mesen 无头模拟器，用于 validate 比对）

## 使用

```powershell
& "D:\SoftWare\Python\python.exe" tools/rom_extract/build_all.py
```

产物落到 `rotk-myriad/data/rom_extracted/`，覆盖原有数据文件。

## 已验证链路（CL-202）

```
Mesen 多帧采集 (sN/)
  → stitch.py          缝合绝对网格 (row,col,tile,pal_group)
  → grid_to_map.py     转地图 JSON（用 tiles.json 反查字符）
  → tile_render.py     CHR ROM 补齐缺图瓦片 PNG
  → tiles.json         登记新瓦片（字符 → 贴图）
```

**实测数据**（city4 采集，18 帧，scroll 148..448）：
- stitch: 68 行 × 32 列 = 2176 格，行范围 18..85
- grid_to_map 首跑: 1743/2176 = 80.10%（93 种瓦片未登记）
- tile_render 补 93 张 PNG（CHR 512 tile + tile-table 256 条，零跳过）
- tiles.json 登记后复跑: **2176/2176 = 100.00%，0 未登记**

## 帧质量过滤（CL-203）

- **地图数据正确性未验收**：缝合结果虽 100% 覆盖 tiles.json，但生成的网格尚无 NPC/出口/spawn 的语义规划，
  直接替换 xuzhou.json 会让 selftest 的「出口格可通行 / spawn 可走」门禁失败（已实测，已回滚）。
- **阶段 1 待做**：stitch 出的网格需要与 ROM 语义（地形/NPC位/通道）对齐后，才能作为正式地图数据。
- **宫殿地图**未走此链路（宫殿已由 CL-35 实证档手工定案，58×30 已落地）。
