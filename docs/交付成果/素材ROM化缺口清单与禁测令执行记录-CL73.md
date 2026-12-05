# 素材 ROM 化缺口清单与禁测令执行记录（CL-73 · 2026-12-05）

> 用户指令（三条硬约束）：①「游戏素材全部换成原作的」②「我提出的素材的问题一个没改，在改完之前禁止测试」③「测试的时候游戏只运行一遍，不要重复运行」。

## 一、角色资产审计（23 个 id）

| 分类 | id | 状态 | 证据 |
|---|---|---|---|
| ✅ ROM 原作 | liuBei（含行走 2 帧）、guanYu、xianDi、caoCao、zhuLing、luZhao | 已替换 | OAM 捕获+CHR 直搬 |
| ⚠️ 占位色块 | chenDeng | 程序化占位（CL-69 M4 前临时） | placeholder_parts.py |
| ❌ AI 残留 | zhangFei（451KB ComfyUI 帧） | **待 ROM 化** | 张飞=桥头剧情 NPC，世界图 OAM 未显形（zf/zf2/zf3 三探针）；需 Q-03 剧情事件帧 |
| ❌ AI 残留 | dongZhuo、luBu（20KB 序章插图合成帧） | **待 ROM 化** | 序章插图 BG 需插图场景捕获（cl35 仅有对话 UI 帧） |
| ❌ AI 残留 | 13 敌军（jiLing/yuanYin/lvFeng/chenLan/yuanShu/leJiu/leiBo/zhangXun/shanZei/touMu/shuiZei/huangJinZei/cheZhou） | **待 ROM 化** | chr-catalog.csv：战斗 CHR 按屏 MMC3 切页上传，PRG 无固定偏移 → 必须战斗场景捕获 |

## 二、已修（用户报障项）

| 报障 | 根因 | 修复 | 验证 |
|---|---|---|---|
| 环境颜色不对/色差 | 图外 Godot 默认灰 #4c4c4c 占 37.5% | MapScene._Draw 全屏黑 + 白名单 | 静态色构对比 ROM 同构 |
| 宫殿围墙部分异色 | 灰底混入的错觉 | 同上 | 墙区色序与 ROM 一致 |
| 残留旧素材画面 | 16 角色 AI/占位（见上表） | **未修完——需捕获，禁测中** | — |

## 三、禁测令影响与解锁条件

- 当前门禁（build/selftest/doc gate）不启动游戏可跑的部分仍绿；shotgate（需启动游戏）**暂停**，直至上表 ❌ 项清零。
- **解锁路径**（按性价比排序）：
  1. **13 敌军**：一次战斗场景捕获（世界图踩 (19,18) 需先满足张飞入队前置旗标→按 ROM 事件顺序驱动）→ CHR 直提 13 套。
  2. **张飞**：同一次捕获中的剧情事件帧（走近 (19,15) 对话后入队动画帧）。
  3. **董卓/吕布插图**：序章插图场景单独捕获（4640-5780 帧区间 BG 渲染）。

## 三·补（CL-74 更新：城内设施 NPC 已修）

| role | 修复方式 | 状态 |
|---|---|---|
| depot（役所史書官） | ROM 长者 9c-9f | ✅ |
| plain（路人/守门兵） | ROM 持械武士 b4-b7 | ✅ |
| inn/weapon/item/training/formation | 同组瓦片 flip 朝向变体 | ✅（个体差异=E 待精修） |

**城市场景（徐州城+world2）NPC 100% ROM**。宫殿场景此前已 100% ROM（CL-74 审计）。

## 四、纪律承诺

- 素材修复期间不启动游戏（禁测令）；
- 解锁后**只跑一遍** shotgate（ref+check 合并为一次 ref 固定+一次 check 判定），不逐视点重跑；
- 单点核对用静态对比（PIL/CHR 直读）替代运行。
