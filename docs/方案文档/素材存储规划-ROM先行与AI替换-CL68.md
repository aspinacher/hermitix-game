# 素材存储规划（ROM 先行复刻 → AI 统一替换 · CL-68 2026-12-05）

> 用户指令：① 先用原作素材把游戏尽快复刻出来，后续统一替换；② 复刻时规划好素材存储位置；③ 地图/建筑同理。
> 原则：**运行时路径稳定**（游戏引用不变），**来源分层**（rom-fc / ai / ph 三源目录），替换=同槽换源，不动映射逻辑。

## 1. 目录规划（现状校准 + 新增 rom-fc 源目录）

```
rotk-myriad/assets/
  tiles/          运行时瓦片（映射表 data/assets/tiles.json 统一指向）
    fcTile_*.png  ROM 直搬瓦片（148 块存量 + 本批补 7 块：tree/mountain/water/bridge/door/house/gate）
    ai_*.png      AI 生成瓦片（存量 7 块改名归档，待替换）
  characters/     角色姿势帧（AI 占位集：264 帧）+ weapons/（6 件）
  rom-fc/         本批新增：ROM 直搬角色素材（FC sprite：刘备/关羽等 16x16 直提）
  intro/ title/ npc/   既有（序章插图/标题剑/NPC 图标）
```

**命名即来源**：`fcTile_*`=ROM 瓦片；`ai_*`=AI 生成；`ph_*`=占位色块（CL-67 部件制）。运行时 JSON（tiles.json/characters.json）只存路径，不存来源——来源看文件名前缀。

## 2. 映射层（零逻辑改动的换源设计）

- `tiles.json`：字符→路径。ROM 化=把 7 条 AI 路径换成 `fcTile_*` 路径（**同字符不改布局**）。
| `characters.json`：path=姿势基名。后续 AI 角色替换=改 path 指向（槽位/锚点不变，CL-67 部件制兼容）。
| `generation_registry.json`：origin 字段已标 comfyui_local/imagegen_cloud/rom_fc（SSOT 不变）。

## 3. 替换纪律（后续统一替换时）

1. 替换只改「路径」不改「映射键」——游戏代码零改动。
2. 每批替换后跑四门禁 + shotgate ref 重建（视觉回归）。
3. 旧源资产移入 `assets/_archive/<源>/`（可追溯），不删。
4. 登记表 history 追加批次（CL-62 纪律）。

## 4. 本批落地范围（ROM 先行）

| 项 | 来源 | 状态 |
|---|---|---|
| 宫殿/城市/大地瓦片 | fcTile（CL-62-D 已落） | ✅ 在用 |
 | 树/山/水/桥/门/房/ Door 7 块 | ROM 世界区 CHR（需 zone 捕获） | ⏳ 本批：捕获驱动 |
| 角色形象 | AI 占位（CL-65/67） | 在用， rom-fc/ 备用 |
| 序章插图 | ROM 实证帧链式放大 | ✅ 在用 |
