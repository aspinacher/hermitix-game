# -*- coding: utf-8 -*-
"""检查 tstd2 下载地图 PNG 规格（是否逐 tile 拼接的真实游戏画面）"""
import os
from PIL import Image
p = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "reference", "tstd2", "map.png"))
img = Image.open(p)
print(f"map.png: {img.size}, mode={img.mode}")
w, h = img.size
print(f"  按 16px tile: {w/16:.1f} x {h/16:.1f}")
print(f"  按 256px 屏幕: {w/256:.2f} x {h/256:.2f}")
# 采样几个像素看是否为有限调色板
colors = img.convert("RGB").getcolors(maxcolors=1000000)
print(f"  不同颜色数: {len(colors) if colors else '>1M'}")
if colors:
    top = sorted(colors, reverse=True)[:10]
    print("  最常见颜色:", top)
