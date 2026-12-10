# -*- coding: utf-8 -*-
"""从 tstd2 真实地图 PNG 中分析并裁切角色精灵候选。
地图是逐 tile(16px) 拼接的真实游戏画面，10 色调色板。
角色精灵特征：16x16 或 16x32 区域，包含肤色/衣色，且与周围地形不同。
先统计地图里城镇区域的 tile 模式，导出几个候选区域供确认。
"""
import os
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
src = os.path.join(ROOT, "reference", "tstd2", "map.png")
OUT = os.path.join(ROOT, "extracted", "sprites")
os.makedirs(OUT, exist_ok=True)
img = Image.open(src).convert("RGB")

# NES 调色板（从之前分析得知）
PALETTE = [(64,96,248),(96,160,255),(127,127,127),(152,232,0),
           (0,0,0),(80,160,0),(255,255,255),(255,216,160),
           (192,112,0),(255,160,0)]
# 肤色近似 = (255,216,160) index 7
SKIN = (255,216,160)

# 在城镇坐标附近扫描 16x16 tile，找含肤色的（角色特征）
spots = [("新野城",3224,2010),("徐州",4629,1659),("荆州城",3289,2315),("成都",374,2347)]
found = 0
for name, cx, cy in spots:
    for ty in range(cy-160, cy+160, 16):
        for tx in range(cx-160, cx+160, 16):
            if tx<0 or ty<0 or tx+16>img.width or ty+16>img.height: continue
            tile = img.crop((tx,ty,tx+16,ty+16))
            colors = list(tile.getdata())
            skin_count = sum(1 for c in colors if c==SKIN)
            if 3 <= skin_count <= 40:  # 可能含角色脸/手
                tile.save(os.path.join(OUT, f"{name}_{tx}_{ty}_skin{skin_count}.png"))
                found += 1
                if found >= 20: break
        if found >= 20: break
    if found >= 20: break
print(f"找到 {found} 个含肤色的 tile 候选")
if found == 0:
    print("提示：地图 PNG 可能不含 NPC 精灵（tstd2 只提取了地形 tile）")
    # 导出几个城镇中心区域看看
    for name, cx, cy in spots[:2]:
        crop = img.crop((cx-64, cy-64, cx+64, cy+64))
        crop.save(os.path.join(OUT, f"preview_{name}.png"))
        print(f"  导出预览 preview_{name}.png (128x128)")
