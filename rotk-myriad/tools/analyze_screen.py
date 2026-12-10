# -*- coding: utf-8 -*-
"""分析重建画面的像素分布，判断内容有效性（无需看图）"""
import os
from PIL import Image
DUMP = os.path.join(os.path.dirname(__file__), "dump")
for name in ["screen_title.png", "screen_stage2.png"]:
    p = os.path.join(DUMP, name)
    if not os.path.exists(p): continue
    im = Image.open(p).convert("RGB")
    colors = im.getcolors(maxcolors=100000)
    colors_sorted = sorted(colors, key=lambda x:-x[0])
    nonblack = sum(c for c,_ in colors if _ != (0,0,0))
    total = im.width * im.height
    print(f"{name}: {im.width}x{im.height}, 非黑像素 {nonblack}/{total} ({100*nonblack//total}%)")
    print(f"  前5色: {[(hex(r<<16|g<<8|b), n) for n,(r,g,b) in colors_sorted[:5]]}")
