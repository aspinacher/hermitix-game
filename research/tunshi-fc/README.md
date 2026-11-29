# tunshi-fc · 取证工程（FC《吞食天地2 诸葛孔明传》逆向分析）

> 取证对象：`D:/Desktop/吞食天地2 诸葛孔明传.nes`（外星科技汉化增强版，iNES，MMC3 族）
> PRG 40×16KB = 640KB · CHR-RAM = 0KB · 固定 bank 39 = CPU `$C000-$FFFF`
>
> **本目录是取证侧产出树，不是游戏工程。** 复刻工程在 [`../../rotk-myriad/`](../../rotk-myriad/)，
> 唯一总闸是 [`../../rotk-myriad/docs/游戏总纲.md`](../../rotk-myriad/docs/游戏总纲.md)。
> 本目录与游戏工程冲突时**以游戏工程（GDD + `game/data/` + 实码）为准**，本目录回改。

---

## 0. 路径解析约定

本目录内所有文档出现的 `调查档案/…`、`数据表/…`、`素材库/…`、`工具链/…`、`设计文档/…`
**一律相对于本目录根（`research/tunshi-fc/`）解析**，而非工作区根。

---

## 1. 这是什么

对外星科技《吞食天地2 诸葛孔明传》增强版 NES ROM 的**逆向取证工程**产出：

| 交付物 | 位置 | 状态 |
|---|---|---|
| **取证结论与复刻可行性报告**（本树总纲） | `设计文档/取证结论复刻可行性报告.md` | ✅ 定稿（取证侧总闸；游戏工程另有 GDD） |
| 地图全链复刻方案 | `设计文档/地图复刻方案.md` | ✅ 定稿 |
| 剧情与关卡复刻方案 | `设计文档/剧情与关卡复刻方案.md` | 🟡 结构定稿，章节划分降级未决 |
| 角色复刻方案 | `设计文档/角色复刻方案.md` | 🟡 结构定稿，属性表降级未决 |
| 字形库映射取证 | `调查档案/glyph-mapping.md` | ✅ 定稿（覆盖 212/256） |
| ROM 结构主报告 | `调查档案/rom-structure.md` | ✅ 定稿（M1-M13 / S1-S10） |
| 机读数据表 | `数据表/` | ✅ 地图域完整；字形表 212/256 |
| 还原素材（**不可分发**） | `素材库/` | ⚠️ 含原版提取物，见可行性报告 §0 铁律 |

---

## 2. 目录结构

```
research/tunshi-fc/
├── README.md                   ← 本文（本树总纲）
├── 调查档案/                   ← 过程性取证档案（可回溯，非施工基准）
│   ├── rom-structure.md        ← ★ ROM 结构主报告（M1-M13/S1-S6 + §12 产出索引）
│   ├── glyph-mapping.md        ← ★ 字形库映射定案（双空间基址/瓦片序/位序/覆盖 212/256）
│   ├── pg36-37-record-domain.md← ★ 页36/37 剧本记录域定案
│   ├── page33-glyph-index-table.md ← ★ 页0x33 字形索引表（一字多码）
│   ├── page66-dialog-font.md   ← ★ 页66 对话字库 B 定案
│   ├── page66-glyph-pairs.md   ← ★ 页66 字库 B 身份与指针对
│   ├── title-font-source.md    ← ★ 标题画面字库来源三路定案
│   ├── xref-c000-analysis.md   ← ★ $C000 渲染器静态反向引用与分派链
│   ├── fixed-bank-disasm.txt   ← 固定 bank 全量反汇编
│   ├── entry-traversal.txt     ← 入口遍历
│   ├── 跑测/                   ← 模拟器跑测产物（含 framebuffer 基线）
│   └── 临时/                   ← 全部可复现脚本（209 个 .py + 中间产物；2026-11-29 实点，旧作 524 为笔误）
├── 设计文档/                   ← 取证侧方案（地图/剧情/角色/可行性报告）
├── 数据表/                     ← 机读数据（CSV）
│   ├── maps/                   ← 地图域全链
│   ├── 数值/                    ← 字形表 + 已定位/否定表
│   ├── 文本/                    ← 剧本记录域正本
│   └── 角色/                    ← 字形表正本、字库 B、名字池
├── 素材库/                     ← 还原素材（⚠️ 原版提取物，不可分发）
│   ├── boot-chr/               ← 224 瓦片图集 + 256 字形表 + ASCII 字库
│   ├── 字形库/                  ← 27 张字形图鉴
│   └── maps/                   ← 世界地图渲染图
└── 工具链/                     ← 模拟器 + 跑测脚本（nesemu/play/rd 等）
```

---

## 3. 核心结论速览

### 3.1 硬件与内存布局

| 项 | 值 |
|---|---|
| Mapper | MMC3 族，40×16KB PRG，CHR-RAM |
| 固定 bank 39 | CPU `$C000-$FFFF` |
| 8KB bank b | `$8000-$9FFF`←r6 / `$A000-$BFFF`←r7 |
| **偏移双口径** | **PRG 空间 = 文件空间 − 0x10**（PRG 已剥 iNES 头） |

### 3.2 地图渲染链（全链闭合）

```
世界网格（bank 0x32 → CPU $9000，PRG 0x65000）
  每格 2 字节 (block_index, tile_bank)   128 列 × 32 行 = 4096 格 = 8KB 整页
  ▼ 块基址 = $8000 + block_index*64（bank = tile_bank），128 字节
块 block = 64 tile 索引(8×8) + 64 attr 位图(8×8)
  ▼ tile 索引 ×4 → 查 tile 表（bank 0x1E/0x20/0x22/0x24，按 group $1D）
tile 表条目 4 字节 = (TL, BL, TR, BR) 象限 8×8 CHR 瓦片编号 ★顺序为 TL/BL/TR/BR，非常规
  ▼ tileId ×16 → PRG 0x37200
CHR-RAM 位图 = 2bpp 16 字节/瓦片（plane0 8B + plane1 8B）
```

**世界全尺寸 16384 × 4096 px**。

### 3.3 文本与字形

- **1 字节 = 1 个 16×16 汉字**（非双字节）。
- 主字库 A = PRG `0x1D810` = 文件 `0x1D820`，8192B = 256 字形 ×32B，PT1 tile `0x100`+。
- 32B = `TL(+0x00)/BL(+0x08)/TR(+0x10)/BR(+0x18)`，**列优先 + LSB-first**。
- 字库页家族：页65-78 共 11+ 套同构独立字库（页66 = 对话字库 B，160 字形）；**任意两页共享字模=0**。
- 身份覆盖 **212/256**（H22/M135/L55，余 U39/X5），正本 `数据表/角色/glyph-table.csv`。
- 控制码：`$FF` = 汉字通路终止、`$FE` = 拉丁通路终止、`$00` = 空槽。

### 3.4 剧本记录域

```
bank 0x36  $9E00(lo)/$9F00(hi)  256 项排序地址表（值域 $A0E0-$BD15）
  ▼
bank 0x37 页0x37 CPU $A0E0-$BD4F（文件 0x6E0F0-0x6FD5F），按 $FF 切 467 条
  [24/20B 数据体]$FF ← 6B 头 + 8B 参数 + 6B 字形号名字槽 + 4B 尾参
  [1-4B 控制记录]$FF ← 首字节 $B0-$BA（10 种，语义未决 R-1）
```

### 3.5 存档/记录码

- 码槽 WRAM `$600C-$600F`（4 位，空位 `$0A`）；校验器 bank17 `$9A00`。
- **6 组合法码** = bank 0x22 CPU `$9D2A` 起、间隔 4B（文件 `0x45D3A`）。
- 默认数据四段拷贝：`$9CBE→$60D8`×30、`$9CDC→$612C`×30、`$9CA5→$6078`×7、`$9CAC→$6012`×18。

---

## 4. 已知缺口（诚实状态）

| 缺口 | 影响 | 关闭路径 |
|---|---|---|
| 室内/子地图未取证（`$48` 域） | 城镇建筑内部不可复刻 | 独立逆向课题 |
| 记录码仅 6 组预置码，无任意进度编码 | 存读档算法需原创 | 原创造血并写入游戏详设 |
| 字库页路由（U-7）未解出 | 窄字库文本寻址不可复刻 | 过渡用 Unicode 直渲 |
| 敌人/道具/升级静态表 NOT_LOCATED | 战斗数值需原创 | 战斗内存 dump（可选增强） |
| 剧本指令 `$B0-$BA` 语义未决 | 剧情表现受限 | `$D530` 断点动态验证 |
| 字形覆盖 212/256 | 部分文本占位 | 真实文本上下文反查 |
| 章节/关卡划分原版无据 | 复刻自定 | 由游戏工程 GDD 定义 |

---

## 5. 复现方式

> **2026-11-29 复现性实证**：map_decode2.py 重跑 7 张地图 CSV（world-grid / blocks-128B /
> tile-table / tile-table-alt / attr-table / event-ptr-tables / map-bank-zones）与正本**逐字节一致**
> （`工具链/临时/audit_repro_map.py`，输出 `工具链/临时/repro_out/`）；209 个取证脚本已从暂存区全量恢复。

```bash
# 环境：Python3（标准库即可）
cd "D:/workspace/hermitix-game/research/tunshi-fc"

# 1) 重生成地图域全部 CSV
python 调查档案/临时/map_decode2.py        # → 数据表/maps/*.csv + world-overview.txt

# 2) 重渲染世界地图
PYTHONPATH=工具链 python 调查档案/临时/worldmap_render.py zones
PYTHONPATH=工具链 python 调查档案/临时/worldmap_render.py

# 3) 事件记录解码
python 调查档案/临时/event_decode.py      # → 数据表/maps/event-records.csv

# 4) 模拟器跑测 / CHR-RAM dump
PYTHONPATH=工具链 python 调查档案/临时/chrdump.py 900 None D:/tmp/chr_title

# 5) 字形库：校准渲染 + 三方证据合并表
python 调查档案/临时/png_glyph.py         # → 素材库/字形库/glyph-atlas-*.png（27 张）
python 调查档案/临时/glyph_anchor.py      # 锚点汉字全 PRG 模式匹配
python 调查档案/临时/build_glyph_table.py # → 数据表/角色/glyph-table.csv + glyph-conflicts.csv

# 6) 剧本记录域
python 调查档案/临时/pg36_37_records.py   # → 数据表/文本/pg36-37-records.csv（256 行）
python 调查档案/临时/page33_index_table.py # → 数据表/文本/page33-index-table.csv（93 组）

# 7) 任意偏移字形 ASCII 渲染（判读用）
python 调查档案/临时/render_any.py 0x84370   # 页66 id0B=加（GT 勘误实例）
```

---

## 6. 证据等级图例

| 标记 | 含义 |
|---|---|
| 【实证 O】 | 固定 bank 反汇编 + ROM 数据搜索/模拟器 dump 双路以上 |
| 【半实证 I】 | 单路证据或结构推断，语义未闭环 |
| 【否定性 N】 | 经系统性排查确认不存在 |
| 【未决 U】 | 两路证据冲突或规律未解出 |

---

*本目录为取证侧产出树。复刻施工基准见 [`../../rotk-myriad/docs/`](../../rotk-myriad/docs/)。*
