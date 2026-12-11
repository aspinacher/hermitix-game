# -*- coding: utf-8 -*-
# 向阶段总结插入地图自提取专项登记段。幂等：已有则跳过。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "地图自提取专项" in doc:
    print("already registered")
    raise SystemExit
sec = """## 二·甲、地图自提取专项（2026-12-11 用户指令：地图必须 ROM 自行导出，网络地图仅参考）

- 判定：当前用 tstd2 整图 PNG 的方式不正确——已改为 ROM 数据驱动
- 已完成：extract_world_map.py 按旧取证 map_decode2 实证格式提取（网格 128x32 格，740 唯一 16x16 瓦片，CHR @0x37200，布局+属性层）→ extracted/world_map_data.json（0152fa7）
- 进行中：map-render 子智能体渲染全图 PNG + 从 ROM 帧采样调色板 + 与 tstd2 参照图布局对比
- 开放题：tile 表组 \$1D 的全图映射（当前 g=0/7 仅实证徐州区域，REA 待办）、attr 字节→调色板语义、tstd2 图 6656x5280 与 ROM 网格 16384x4096 的幅面关系
- 下一步：渲染验证通过后，Godot 改 TileMap 数据驱动渲染（替换整图 PNG sprite）

"""
doc = doc.replace("## 二、待精修（下一步）", sec + "## 二、待精修（下一步）", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("inserted")