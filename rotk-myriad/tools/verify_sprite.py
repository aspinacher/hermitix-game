# -*- coding: utf-8 -*-
"""验证裁出的 32x32 是否是角色精灵（而非地形）"""
import os
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
p = os.path.join(ROOT, "game", "assets", "player_sprite.png")
im = Image.open(p).convert("RGB")
SKIN=(255,216,160); BLACK=(0,0,0)
w,h = im.size
print(f"size={w}x{h}")
# 逐行统计肤色和黑色分布（角色通常：上部肤色集中=头，中间有肤色=手）
for y in range(0,h,2):
    skin=sum(1 for x in range(w) if im.getpixel((x,y))==SKIN)
    blk=sum(1 for x in range(w) if im.getpixel((x,y))==BLACK)
    colors=len(set(im.getpixel((x,y)) for x in range(w)))
    bar = "#"*skin + "."*blk
    print(f"y={y:2d} skin={skin:2d} black={blk:2d} colors={colors} |{bar}")
