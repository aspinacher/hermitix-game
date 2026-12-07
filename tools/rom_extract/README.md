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
| `event_extract.py` | 事件记录解析 | ROM + event-records.csv | 事件坐标点 JSON |
| `map_event_map.py` | 地图号 → event_idx 映射 | ROM | 映射表 JSON |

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
- **宫殿地图**未走此链路（宫殿已由 CL-35 实证档手工定案，58×30 已落地）。## 完整链路实测结果（CL-204）

city-both 采集（含 s8 @y=16 补上北段）→ 完整覆盖 84 行：

| 步骤 | 结果 |
|---|---|
| stitch | 12 帧采用 / 6 帧剔除（非 8 对齐），行范围 2..85 全覆盖无缺口 |
| grid_to_map | 84 x 30 = 2520 格，首跑 99.52%，补 12 张后 100.00% |
| tile_render | 累计补 105 张 PNG（93 + 12），CHR 512 / tile-table 256，0 跳过 |
| tiles.json | 202 → 307 条 |
| semantics | 连通域 18 → 3（修正 12 条地面瓦片 blocked 后），最大域 2111 格 |

**关键发现：通行语义错误**
- 㐃/㐂/㐁/㐇 等 12 条「红毯甬道 / 汉白玉地坪 / 土路」瓦片被登记为 blocked: true
- 后果：整条中央通道被堵，spawn 只能到 817 格；修正后可达 2111 格（+158%）
- 这批旧条目是手写别名表，名字里写着「通行别名(blocked=阻断)」但语义与瓦片实际用途相反


## 事件记录格式（CL-205，反汇编实证）

来源：`research/tunshi-fc/调查档案/fixed-bank-disasm.txt` $DA17-$DA4D

```
$DA17  LDA ($F3),Y   INY      ; 第 1 字节
$DA1A  CMP $0C                ; vs X（零页 $0C）
$DA1C  BNE $DA35              ; 不等 → 跳 4 字节
$DA1E  LDA ($F3),Y   INY      ; 第 2 字节
$DA21  CMP $0D                ; vs Y
$DA25  LDA ($F3),Y   INY      ; 第 3 字节
$DA28  CMP $0E                ; vs $0E
$DA2C  LDA ($F3),Y   INY      ; 第 4 字节
$DA2F  CMP $0F                ; vs $0F
$DA33  BEQ $DA41              ; 四字节全等 → 命中，$F2 bit0 置位
$DA35-$DA38  INY x4            ; 不等 → 下一组
$DA3B  CPY #$28               ; 40 字节 = 10 组 x 4
$DA3D  BNE $DA17              ; 循环
```

组格式：`(x, y, e, action)`；匹配 $(0C,0D,0E,0F) 四元组。
指针：`$6500+$1F`=tag，`$8800+$1F`=lo，`$8840+$1F`=hi，零页 `$F4:$F3`=记录地址。
触发前提（M11）：该格 CHR 象限编号为 0（空瓦片）才查事件表。

**v1 → v2 修正**：`event-records.csv` 的 `record_bytes_32` 只存前 32 字节（8 组），
而反汇编 `CPY #$28` 证明是 40 字节（10 组）。v2 改为 ROM 直读，
点数 1738 → **2171（+25%）**，这 433 个点此前完全丢失。

**实测规模**：256 事件 / 218 非空 / 2171 坐标点 / 206 种 action 值。
action 值域连绵（0x00-0xFF），不是简单枚举，而是脚本字节码。

## 地图号 → event_idx 映射（CL-206，字节级反汇编）

**反汇编原文复核**（$F29D-$F2AE，逐字节）：

```
$F29D  A0 19     LDY #$19          Y = 25
$F29F  A5 47     LDA $47           A = 地图号
$F2A1  D9 B0 F2  CMP $F2B0,Y       A vs thr[Y]
$F2A3  F0 05     BEQ $F2AB         相等 → 跳 $F2AB
$F2A5  88        DEY               不等 → Y--
$F2A6  10 F6     BPL $F29F         Y >= 0 继续
$F2A9  A0 0F     LDY #$0F          兜底 Y = 15
$F2AB  84 1F     STY $1F           event_idx = Y
```

> ⚠️ **之前的反汇编文本把 `F0` 误标成 `BCS`**，导致语义完全反了：
> BCS 版本会变成「找第一个 thr[Y] <= map」的区间判定，
> 实际是 BEQ「精确查找」（找不到就落兜底 15）。

**同时解出瓦片色组 $48 的来源**（$F283-$F292）：

```
$48 = (map_id & 1) ? (B700[map_id>>1] & 0x0F)
                   : ((B700[map_id>>1] >> 4) & 0x0F)
```

即 `B700` 是 4-bit 打包表，一个字节存两张图的色组。

**实测结果**：26 张图有事件表（地图号 3/4/5/17/18/34/39/42/53/54/61/62/64/81-85/93/97/101/102/104/108/109/159），
其余地图落兜底 event 15。

**重要限制**：218 个非空事件中只有 26 个走这张表，其余 192 个由脚本挂载。
**宫殿不在 26 张之列**——印证了此前实测结论：宫殿剧情（曹操对话→朱灵/露昭入队）
是脚本驱动的，不是事件表驱动的。

## 采集文件格式（CL-208，实测纠正）

| 文件 | 真实格式 | 易错点 |
|---|---|---|
| `pal.txt` | **文本 CSV**（逗号分隔十六进制），32 项 = 8 组 x 4 色 | ❌ 不能按二进制读！按字节读会得到 ASCII 码（0x30='0'、0x2c=','） |
| `chr.bin` | 二进制 8192 字节 = 512 个 8x8 tile，2bpp | 每个 tile 16 字节：前 8 行低位平面 + 后 8 行高位平面 |
| `oam.bin` | 二进制 256 字节 = 64 个 sprite，每项 4 字节 | 字段顺序 `y, tile, attr, x`；y>=240 表示隐藏 |
| `nt0.csv` | 文本 CSV，32x30 tile 索引 | BG 名称表 |
| `nt0_attr.txt` | 文本 CSV，一行 hex 字节 | 见 stitch.py 的 240B/64B 双分支解析 |

**OAM 角色构成**（palace2 实测）：
- 每个角色 = 4 个 sprite = 2x2 排列 = **16x16 像素**
- 但原作角色实际视觉高度约 32px（参考图 01 刘备可见上半身+衣摆）
- 组内排布：`(x,y)` `(x+8,y)` `(x,y+8)` `(x+8,y+8)` → tile 顺序 TL/BL/TR/BR
- 相邻 quad 的 y 差 = 16px，是**不同角色**而非同一角色的上下半身

**调色板分组**：attr bit0-1 选 0-3 组；但 pal.txt 有 8 组，
sprite 可能用 0-3，BG 用 4-7（待验）。

## CHR 与 sprite 的根本问题（CL-209，未解决）

**实测结论：采集的 `chr.bin` 快照不含角色 sprite 像素。**

证据链：
1. `chr.bin` 8192B = 512 tile，PT0（偏移 0）与 PT1（偏移 4096）都已渲染全览
2. PT0 全 512 tile：噪声状随机像素，无任何可辨认图形
3. PT1 全 256 tile：**汉字字库 + 建筑纹样**，无人物
4. OAM 里角色用 tile 0x14/0x5C/0x98 等，在两个 PT 里都不是人物

**推断**：本作 CHR RAM 是动态分页的（ROM 结构档 M9 记载：
boot 时上传 224 瓦片到 PT0 与 PT1；S4 记载字库上传到 PT1 tile 0x100+）。
角色 sprite 的 CHR 数据在 MMC3 的 reg2-5 分页中，可能：
- 采集帧时该页已被切走（Mesen 快照只捕获当前 PPU 可见的 8KB）
- 或被上传到 PPU 但采集代码没有正确 dump（需检查 MesenCapture 的 chr.bin 导出实现）

**验证方向**（下一轮）：
1. 读 `tools/mesen_capture/Program.cs` 的 chr.bin dump 实现，确认是 `PPU.GetChrRom()` 还是逐字节读
2. 若是 `GetChrRom()` 且本作 CHR-RAM 为空则返回空；需改为读 PPU 内存 `$0000-$1FFF`
3. 或在角色出现的帧上（如参考图 02 那样的对话帧）设断点 dump

**当前可用结论**：
- `pal.txt` 文本 CSV 解析已修正（8 组 x 4 色）
- OAM 结构已实证：每角色 4 sprite = 2x2 = 16x16，字段 `y,tile,attr,x`
- 角色像素尺寸经参考图 02 交叉验证 = **16x16**（大头小身 Q 版）

## sprite 提取的未解问题（CL-210，**诚实登记：未解决**）

**已确认的事实**（有证据）：
1. `pal.txt` 是文本 CSV，32 项 = 8 组 x 4 色 —— 已修正
2. OAM 字段 `y, tile, attr, x`，y>=240 隐藏
3. `chr.bin` 8KB 全览已渲染：PT0 是噪声、PT1 是**汉字字库 + 建筑纹样**
4. 参考图 02 交叉验证：原作角色（关羽/刘备）是 16x16 大头小身 Q 版

**未解决的问题**：
按 8x16 模式（y 差 8 + tile 连续）提取出的图，与参考图 02 的角色**不是同一个东西**：
- 参考图关羽：白/粉色武将轮廓，有手臂衣摆
- 我提取的：红金配色的对称图案，更像建筑装饰纹样

**可能原因**（待验证，非结论）：
1. `chr.bin` 快照不含角色 sprite 页 —— 本作 CHR-RAM 由 MMC3 reg2-5 动态分页，
   Mesen 的 `GetMemoryValues(MemNesChrRam, 0, 0x2000)` 只取当前映射的 8KB
2. 采集帧 `city4/s0` 时角色尚未出现或已消失（该帧 scroll=240，是城中段）
3. sprite 的实际 CHR 页需要从 Mesen 的 PPU 分页寄存器（reg2-5）反查

**下一轮第一动作**：
在**参考图 02 那样有明显角色+对话框的帧**上采集（不是走路帧），
并同时 dump MMC3 的 reg2-5 值，据此定位 sprite 的 CHR 页。

## sprite 提取突破（CL-211，问题已解决）

**决定性证据：本作是 8x8 sprite 模式，不是 8x16。**

证据：`city4/s0` 的 OAM 中
- `y=75` 行 tile = `0x5E, 0x5C, 0x76, 0x74`（attr 全 0x40）
- `y=83` 行 tile = `0x5F, 0x5D, 0x77, 0x75`（attr 全 0x40）
- 两行 **tile 不同**（0x5E vs 0x5F），且 y 差 8
- 若是 8x16 模式，一条 OAM 项就占 16 高，两行会重叠 → 矛盾

**角色 = 2 列 x N 行的 sprite 矩阵**（N 不固定）：

| 位置 | sprite 数 | 尺寸 | 类型 |
|---|---|---|---|
| x=128/136, y=75/83 | 4 | 16x16 | 站立/对话角色 |
| x=144/152, y=75/83 | 4 | 16x16 | 站立角色 |
| x=128/136, y=107/115 | 4 | 16x16 | 站立角色 |
| **x=160/168, y=107..131** | **8** | **16x32** | **全身角色** |

**关键**：全身角色是 8 个 sprite = 2 列 x 4 行 = 16x32 像素。
上部（y=107/115）是红金头盔头部，下部（y=123/131）是绿色袍服身体。
与参考图 02 的原作关羽（白粉武将，有完整身体）风格一致。

**sprite_extract.py v4 用法**：
```
# 列出所有角色候选
python sprite_extract.py --capture <dir> --out <dir> --list

# 提取指定位置的完整角色
python sprite_extract.py --capture <dir> --out <dir> --name liuBei --x 160 --y 107
```

**之前 12 轮排查错在哪**：
- 误判为 8x16 模式（y 差 8 + tile 连续只是巧合，相邻 tile 常被成对使用）
- 只取 4 个 sprite（2x2）就当成角色，实际全身角色需要 8 个（2x4）
- 没把 OAM 按 x 列分组看整体布局，只按 y 行切
## 已知边界（v1.0）

- 新地图暂存为候选：rotk-myriad/data/maps/candidates/xuzhou_rom.json（30x84）
  不接入现役流程——现役 4 项 selftest 断言（CL-03 宫门关羽 (9,7)、CL-05 史書官站位、
  CL-30 spawn、CL-42-R1 相机）都硬编码了旧 24x15 图的坐标。
- 切换前置条件：这些断言的语义坐标需先由 ROM 事件表推导后重写，才能整体切换。
- 候选图不进加载：Io.ListFiles 只列当前目录不递归，candidates/ 子目录不会被读。
- **事件映射只覆盖 26/218**：`map-event-map.json` 解的是事件表驱动的 26 张图；
  其余 192 个事件由脚本挂载，需要另解脚本侧的事件挂载逻辑。
- **宫殿/徐州 靠脚本**：宫殿剧情、市区 NPC 均不在事件表内。

## CL-212 落地（2026-12-07）

72 张 bodies 贴图已由 ROM 直提替换 AI 生成批（liuBei/guanYu/caoCao/xianDi/zhuLing/luZhao 各 12 张），
AI 原图备份在 `.tmp/bodies_ai_backup/`。映射：liuBei=fullChar(8sprite)、guanYu=standA、caoCao=standB、xianDi=standC。
selftest 99 PASS / 0 FAIL。
