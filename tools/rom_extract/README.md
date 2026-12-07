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

## 数据源

- ROM 原始文件：`research/tunshi-fc/rom_capture.nes`
- 数据表：`research/tunshi-fc/数据表/`（map-grid / blocks-128B / tile-table / attr-table / event-records / text-records 等）
- 运行态真值：`tools/mesen_capture/`（Mesen 无头模拟器，用于 validate 比对）

## 使用

```powershell
& "D:\SoftWare\Python\python.exe" tools/rom_extract/build_all.py
```

产物落到 `rotk-myriad/data/rom_extracted/`，覆盖原有数据文件。
