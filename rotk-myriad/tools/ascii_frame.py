# -*- coding: utf-8 -*-
"""把真实帧量化成文本预览，供无图像输入模型检查布局。"""
import os
from PIL import Image

path = os.path.join(os.path.dirname(__file__), "dump", "shot900.png")
im = Image.open(path).convert("RGB").resize((128, 60), Image.Resampling.BOX)
colors = [(0,0,0),(255,255,255),(0,235,219),(231,0,89),(255,154,56),(255,231,162),(203,77,12),(158,255,243)]
chars = " WCROSBc"
lines = []
for y in range(im.height):
    line = ""
    for x in range(im.width):
        p = im.getpixel((x,y))
        idx = min(range(len(colors)), key=lambda i: sum((p[j]-colors[i][j])**2 for j in range(3)))
        line += chars[idx]
    lines.append(line.rstrip())
out = os.path.join(os.path.dirname(__file__), "dump", "shot900_ascii.txt")
open(out, "w", encoding="utf-8").write("\n".join(lines))
print(out)
