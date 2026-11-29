# 数据表正本 / 作废清单（2026-11-29 建）

> 本文件为 `数据表/` 的单一事实源索引：哪些 CSV 是复刻施工正本、哪些已作废或受限、列语义易错点。
> 依据：`调查档案/资料核查_文本域_20261129.md`、`调查档案/资料核查_地图域_20261129.md`（ROM 直读回验）。

## 1. 正本（施工直接引用）

| 域 | 文件 | 状态 |
|---|---|---|
| 地图 | `maps/world-grid.csv`（4097）、`maps/blocks-128B.csv`（1042，注意 §4 的 0x36 限制）、`maps/blocks-128B-0x38-override.csv`（24）、`maps/tile-table.csv` / `tile-table-alt.csv` / `attr-table.csv`（各 4097）、`maps/event-ptr-tables.csv`（769）、`maps/event-records.csv`（257）、`maps/map-bank-zones.csv`（8） | ROM 回验一致；map_decode2.py 重跑逐字节一致 |
| 文本/剧本 | `文本/pg36-37-records.csv`（256 行 = 256 指针项）、`文本/glyph-table.csv`（256 行，字库页解码用）、`文本/page33-index-table.csv`（93 组）、`文本/text-control-codes.csv` | 与 ROM 段首集合 0 偏差 |
| 角色 | `角色/glyph-table.csv`（字形身份正源，212/256 覆盖）、`角色/fontB-identity.csv`（160）、`角色/name-pool.csv`、`角色/hanzi-to-glyph.csv`、`角色/glyph-conflicts.csv` | 判读链：hanzi_worker > hanzi_myread > hanzi_old_fontmap |
| 数值/字库 | `数值/characters.csv`、`items.csv`、`monsters.csv`、`skills.csv`（**NOT_LOCATED 字段见可行性报告**）、`数值/located-tables.csv`、`数值/menu-strings-bank12.csv`、`数值/money-score.csv` | 静态表未定位的字段需运行时 dump 或原创 |
| 调色板 | `palettes.csv`（16 条 × 16 色，NES 原始索引） | 路径以本文件为准（旧文档 `数据表/素材/palettes.csv` 有误） |

## 2. 作废 / 受限（勿用于施工）

| 文件 | 状态 | 原因 |
|---|---|---|
| `文本/scenario-runs.csv` | **DEPRECATED** | 页36/37 记录区 `prg_offset` 列 `-$2000` 偏置错误；decoded 列虽为合法 UTF-8 中文，但系错误偏移解出的无效文本。正本 = `文本/pg36-37-records.csv` |
| `文本/story-segments.csv` | **DEPRECATED** | 同上 |
| `文本/text-records.csv` | **DEPRECATED** | 同上 |
| `maps/map-blocks.csv`（1213 行） | **DEPRECATED（旧版 schema）** | 已被 `maps/blocks-128B.csv` 取代 |
| `maps/map-grid.csv`（5121 行） | **DEPRECATED（旧版 schema）** | 已被 `maps/world-grid.csv` 取代 |
| `maps/tile-code-map.csv`（185 行） | **DEPRECATED（旧版 schema）** | 已被 `maps/tile-table*.csv` 取代 |
| `数值/font-map.csv` | **受限** | 「推测汉字」列仅在 `0x30` 以下区间可信；`0x30` 以上已被目视推翻。字形身份一律用 `角色/glyph-table.csv` |
| `文本/glyph-table.csv` | 正本但**注意** | 与 `角色/glyph-table.csv` 不同 schema（本件为文本页解码表）；字形身份判读以 `角色/` 版为准 |

## 3. 列语义易错点（进管线前必读）

1. **`文本/pg36-37-records.csv` 的 `cpu_addr_hex` 列名误导**：其值 = `ptr_stored − $2000`，是同一物理字节的 **$8000 窗口等价位**，不是运行时 CPU 地址；**正确文件偏移在 `prg_offset_hex` 列**。
2. 同表有 **1 行 `prg_offset` 为空**：对应指针未落在记录头（`on_record_start=N`，255/256 命中为正本预期值）——管线遇空值须兜底跳过，不得填 0。
3. **`maps/blocks-128B.csv` 的 tile_bank=0x36（十进制 54）行是原视图**：25 个 0x36 格在覆写表 `$6320`（file `0x65330+block_index`）25/25 非零 → 运行时块数据读 bank 0x38；施工用 `maps/blocks-128B-0x38-override.csv`（23 块，逐字节回验 ROM）。
4. `maps/map-bank-zones.csv` 的 `tile_bank_8kb` 列为**十进制**（54=0x36、56=0x38），与文档十六进制表述换算时勿直读。
5. `文本/text-control-codes.csv` 的 `$B4` occurrences=13 与 ROM 实测 14 差 1（挂起 U2）；其余九项与 ROM 一致。

## 4. 修订记录

- 2026-11-29：建立本文件（文本域核查 B5/B6 + 地图域核查 B12 的落地动作）。