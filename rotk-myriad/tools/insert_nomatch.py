# -*- coding: utf-8 -*-
# 向阶段总结插入布局对比 NO-MATCH 与图集假说（幂等）。
import os
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "实施文档", "00-阶段总结.md")
doc = open(P, encoding='utf-8').read()
if "NO-MATCH" in doc and "图集假说" in doc:
    print("already registered")
    raise SystemExit
sec = """## 二·己、布局对比 NO-MATCH 与图集假说（2026-12-11 map-layout-verify 数值判定）

- 数值判定：ROM 布局海洋掩码 vs tstd2 海洋掩码，8 种方向假设相关系数全部 ≈0（最优 rot180=0.0151）→ 布局不对应
- 幅面矛盾：ROM 网格渲染 16384x4096（宽高比 4.0）vs tstd2 6656x5280（1.26）——两者不可能是同一投影
- **图集假说**：bank$32 的 128x32 网格页可能是全部地图的格元图集（世界+城镇+室内打包），世界地图=其中一条子路径；0.973 平滑度=图集邻接格天然相关
- 判定性实验（下轮）：模拟器走到野外，捕获实际屏幕 NT，在网格页中定位该 32x28 块 → 确立坐标锚点；定位不到则图集假说成立、世界另有数据源
- 现状：游戏暂用 tstd2 参照图（已登记为过渡）；ROM 数据层（网格/块/tile 表 v2）仍为 ROM 真值待正确解读

"""
doc = doc.replace("## 三、关键文件", sec + "## 三、关键文件", 1)
open(P, 'w', encoding='utf-8').write(doc)
print("inserted")