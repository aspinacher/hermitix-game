# FC《吞食天地2 诸葛孔明传》复刻方案-v1.md

> 编制日期：2026-12-07
> 方案定位：从「逐图试玩式修复」转向「脚本解析 ROM 全量数据 → 逻辑等价复刻」的整体路线图。
> 核心原则：所有素材、地图、剧情、事件、战斗数据均由脚本从原 ROM 或已存档数据表中提取，不靠人工截图逐张对照；用户参考图仅作验收基准，不作施工数据源。

## 一、目标与验收标准

### 1.1 目标

用 Godot 4.7.2 Mono 完整复刻 FC《吞食天地2 诸葛孔明传》的游戏逻辑与视觉呈现，所有内容与原作一致。

### 1.2 验收标准（可客观检验）

1. **数据一致性**：每一张地图、每一个角色、每一场战斗、每一段对话，都能追溯到 ROM 中的具体偏移/记录编号
2. **脚本可复现**：一条命令即可从 ROM 原始文件生成所有复刻数据（地图/角色/对话/战斗/道具）
3. **逻辑等价**：剧情推进、战斗规则、道具效果、阵形策略与原作行为一致
4. **视觉一致**：tile 排列、色组、角色 sprite 朝向与原作像素级对应（Mesen 无头截图逐格比对通过率 ≥ 99%）
5. **零人工素材**：不允许出现手工绘制的素材文件，所有素材由脚本从 CHR ROM / tile table 生成

## 二、数据源与解析工具链

### 2.1 已就位的数据源

| 数据源 | 位置 | 状态 | 说明 |
|---|---|---|---|
| ROM 原文件 | `research/tunshi-fc/rom_capture.nes` | ✅ | 32KB PRG + 8KB CHR |
| 地图 grid | `research/tunshi-fc/数据表/maps/map-grid.csv` | ✅ | 128×32 block 索引 + tile bank |
| blocks 128B | `数据表/maps/blocks-128B.csv` | ✅ | 每 block = 64 tile idx + 64 attr |
| tile table | `数据表/maps/tile-table.csv` | ✅ | tile idx → (TL,BL,TR,BR) 四象限 CHR |
| attr table | `数据表/maps/attr-table.csv` | ✅ | 色组表 |
| 事件记录表 | `数据表/maps/event-records.csv` | ✅ | 257 条事件记录（每记录 32 字节） |
| 事件指针表 | `数据表/maps/event-ptr-tables.csv` | ✅ | 各组事件指针 |
| 文本记录表 | `数据表/text/text-records.csv` | 🔶 待确认是否全量 | NPC 对话/剧情文本 |
| 字模表 | `数据表/font/font-map.csv` | 🔶 待确认完整度 | FC 汉字 → CHR tile 映射 |
| 角色/敌人数据 | `数据表/characters/` | 🔶 待整理 | 武将属性/兵种/计策 |
| 道具数据 | `数据表/items/` | 🔶 待整理 | 武器/防具/道具属性 |
| 战斗数据 | `数据表/battle/` | 🔶 待整理 | 敌军编制/战斗地形/AI |

### 2.2 已就位的解析工具

| 工具 | 位置 | 类型 | 用途 |
|---|---|---|---|
| MesenCapture | `tools/mesen_capture/` | C# 无头模拟器 | 运行态真值采集：帧截图/NT/属性表/OAM/WRAM/断点 |
| map_decode2.py | `research/tunshi-fc/调查档案/临时/map_decode2.py` | Python 解码器 | 地图 grid → block → tile table → 像素图（权威解码器） |
| 地图格式文档 | `research/tunshi-fc/调查档案/` | 文档 | ROM 地图/事件/文本格式说明 |

### 2.3 需要新增的常驻脚本（全部进 tools/，不堆 .tmp）

1. **`tools/rom_extract/map_extract.py`**：从 ROM + 数据表提取指定地图，输出 tile grid + attr grid + JSON 格式，供 Godot 直接加载
2. **`tools/rom_extract/event_extract.py`**：解析 event-records，输出剧情事件 JSON（对话/入队/战斗/传送/旗标/是否框）
3. **`tools/rom_extract/text_extract.py`**：提取全量对话文本，按章节/地图归类（含对话人 ID 关联）
4. **`tools/rom_extract/sprite_extract.py`**：从 CHR ROM + OAM 模式表生成角色四向 sprite sheet（含待机动画帧）
5. **`tools/rom_extract/battle_extract.py`**：提取战斗编制/敌军数据/阵形数据
6. **`tools/rom_extract/item_extract.py`**：提取道具/武器/防具数据
7. **`tools/rom_extract/validate.py`**：一致性校验——提取结果与 Mesen 运行态截图逐格比对，输出差异报告

### 2.4 解析流水线总入口

`tools/rom_extract/build_all.py`：一条命令跑完全量提取，产物落到 `rotk-myriad/data/rom_extracted/`，覆盖原有数据文件。

## 三、复刻架构与分层

### 3.1 数据层（纯由脚本生成，人工零修改）

```
rotk-myriad/data/rom_extracted/
  maps/              # 每章各地图 tile grid + attr grid + 事件表
  characters/        # 武将属性 + sprite sheet 索引
  items/             # 道具/武器/防具数据
  battles/           # 战斗编制 + 敌军数据 + 阵形
  text/              # 全量对话文本（按地图/事件索引）
  manifest.json      # 提取清单：来源 ROM 哈希 + 提取脚本版本 + 提取时间
```

### 3.2 逻辑层（行为等价复刻，不照抄 ROM 反汇编代码）

- **地图系统**：tile 渲染 + 碰撞 + 事件触发（踩格/对话/调查）
- **剧情系统**：旗标驱动 + 事件脚本解释器（对应 ROM event-record 字节码）
- **战斗系统**：回合制 + 计策/阵形/地形/武将技
- **成长系统**：升级/兵种/装备/计策学习
- **道具系统**：背包/装备/使用/商店

### 3.3 渲染层（像素级对齐 ROM）

- tile map 渲染：tile idx + 色组 → CHR 四象限合成
- 角色 sprite：四向行走 + 待机动画
- UI：对话框/菜单/状态栏 全部按 ROM 像素级复刻

## 四、实施路线（按顺序，每阶段可独立验收）

### 阶段 0：基础设施就位（当前 = E1）

- [x] MesenCapture 无头采集工具可用
- [x] map_decode2.py 权威解码器可用
- [x] 数据表（map-grid/blocks/tile-table/attr-table/event-records）已就位
- [x] `tools/rom_extract/` 骨架 + 5 个脚本：map_extract / stitch / grid_to_map / tile_render / validate
- [x] 提取产物目录雏形（.tmp 验证期，迁移到 rotk-myriad/data/rom_extracted/ 待 v1.0）
- [ ] `build_all.py` 单命令全量提取 + manifest 生成（v0.2）

**验收（阶段 0）**：脚本骨架 + 链路打通 + 单地图提取与 Mesen 比对框架就绪。

**当前状态**：map_extract.py v0.1 出 JSON 通了；validate.py v0.1 比对框架通了；v0.1 用单 block 填充仅作链路演示，0% match 属预期。

**下一步**：v0.2 正确解析多 block 城市地图布局（map-grid + block 指针链），目标宫殿地图 match ≥ 95%。

### 阶段 1：地图提取与渲染验证

- [ ] map_extract.py：输入地图编号 → 输出 tile grid + attr grid JSON
- [ ] 地图渲染层改造：从 rom_extracted 读数据，不再读手写汉字网格（脚本链已通，待链路正式接入）
- [ ] validate.py：提取的地图与 Mesen 运行态截图逐格比对，通过率 ≥ 99%
- [ ] 宫殿地图（xuzhou_palace）全量重建并通过比对
- [ ] 市区地图（xuzhou）全量重建并通过比对

**验收**：宫殿/市区两张图与 Mesen 截图像素级一致（允许 <1% 差异来自运行态 sprite 遮挡）。

### 阶段 2：角色 sprite 提取

- [ ] sprite_extract.py：从 CHR ROM + OAM 模式生成角色 sprite sheet
- [ ] 刘备/关羽/张飞/曹操/献帝/朱灵/路昭 等关键角色四向 + 待机帧
- [ ] sprite 与 ROM OAM 逐像比对
- [ ] 角色朝向系统接线（行走改朝向、待机动画）

**验收**：关键角色 sprite 与 ROM 截图像素级一致；四向朝向正确切换；待机动画循环播放。

### 阶段 3：剧情事件系统

- [ ] event_extract.py：解析 event-records 32 字节格式 → JSON 事件脚本
- [ ] 事件脚本解释器：支持对话/入队/离队/给金/给道具/战斗/传送/旗标/是否框/章节推进
- [ ] 开篇剧情全量还原（御座曹操→朱灵路昭入队→走廊关羽跑入→出宫→市区张飞跑入→董承/布阵/山洞线索 NPC）
- [ ] 「跑入」事件类型（关羽从上方、张飞从右方）实现

**验收**：开篇 5 个入队/对话事件与原作流程完全一致，对话文本一字不差。

### 阶段 4：战斗系统基础

- [ ] battle_extract.py：提取敌军编制/战斗地形/阵形数据
- [ ] 战斗场景基础：回合制 + 普攻 + 伤害计算
- [ ] 阵形系统：全部阵形效果
- [ ] 计策系统：野外用 + 战斗用计策
- [ ] 装备系统：武器/防具/饰品 属性与效果

**验收**：第一场战斗（vs 纪灵？）数值与原作一致。

### 阶段 5：大地图与世界探索

- [ ] 世界地图提取（world1-world5）
- [ ] 大地图行走 + 遇敌 + 地形效果
- [ ] 城池/村落/山洞 出入口衔接
- [ ] 章节推进与地图切换

**验收**：第一章完整大地图可走，城池可进出，遇敌率与敌群配置与原作一致。

### 阶段 6：全章节复刻

- [ ] 第二章 讨伐袁术
- [ ] 第三章 斩颜良诛文丑
- [ ] 第四章 过五关斩六将
- [ ] 第五章 三顾茅庐
- [ ] 第六章 赤壁之战
- [ ] 第七章 荆州攻略
- [ ] 第八章 西川攻略
- [ ] 第九章 北伐中原
- [ ] 第十章 一统天下

**验收**：每章开始和结尾的关键事件与原作一致。

## 五、质量保证体系

### 5.1 三层校验

1. **静态校验**：提取脚本单元测试（输入已知 ROM 片段 → 输出与预期一致）
2. **运行态校验**：Mesen 无头运行到指定位置 → 截图/内存 → 与复刻同位置截图/状态逐格/逐字节比对
3. **回归测试**：selftest 全量 99+ 项，每次构建必跑

### 5.2 差异处置流程

- 发现差异 → 定位是「提取脚本 bug」还是「复刻逻辑 bug」
- 提取脚本 bug → 修脚本 → 重跑提取 → 再比对
- 复刻逻辑 bug → 对照 ROM 反汇编/运行态 → 修逻辑 → 再比对
- 差异 ≤ 1 像素（舍入误差等）→ 登记备案，不阻塞

### 5.3 不做的事（防镀金）

- 不做高清重制（所有素材 1:1 像素复刻）
- 不做新增剧情/角色/道具
- 不做联网/存档云同步等额外功能
- 不改原作平衡性（数值完全照搬）

## 六、风险与应对

| 风险 | 概率 | 影响 | 应对 |
|---|---|---|---|
| 事件记录 32 字节格式未完全解析 | 中 | 高 | Mesen 设断点对比运行态行为，逐字段反推；必要时用调试器单步跟踪 |
| 文本编码/压缩格式复杂 | 中 | 中 | 已有 font-map 作为基础；先提取常用段，逐步完善 |
| 战斗算法细节复杂 | 中 | 高 | 先用 Mesen 抓不同等级/装备的战斗数值，拟合公式，再验证 |
| 运行态量（如 $48 group）难以静态获取 | 低 | 中 | Mesen 断点 + GetMemoryValues，必要时用 debugger API 单步 |
| 代码规模膨胀（MapScene 953 行） | 高 | 中 | 按模块拆分：事件解释器独立、战斗系统独立、渲染独立 |

## 七、当前进度与下一步

### 已完成
- 宫殿地图角色位修正（Mesen OAM 真值）
- 墙色修正（用户参考 + Mesen 属性表验证）
- 对话框风格修正（黑底白框全宽）
- MesenCapture 无头采集工具（12+ 场景、断点、内存读取）
- 18 帧 ROM 城区真值采集 + 68 行绝对网格缝合
- 9 张用户参考图归档（仅作验收基准）
- A1 曹操对话→朱灵/露昭入队（机制层 + 数据层，99P/0F）

### 下一步第一动作
**阶段 0 收尾**：建立 `tools/rom_extract/` 骨架 + `map_extract.py` 第一个可用版本（宫殿地图 → JSON → Godot 加载 → 与 Mesen 比对）。
