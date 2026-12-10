# -*- coding: utf-8 -*-
"""解码 dump/i_<tag>.gd → PNG + 彩色 ASCII 预览。用法: view_gd.py <tag>"""
import os, sys
from PIL import Image

DUMP = os.path.join(os.path.dirname(__file__), "dump")
tag = sys.argv[1] if len(sys.argv) > 1 else "title"
gd = os.path.join(DUMP, f"i_{tag}.gd")
data = open(gd, "rb").read()
assert data[:2] == b"\xff\xfe", "bad gd"
w = int.from_bytes(data[2:4], "big"); h = int.from_bytes(data[4:6], "big")
raw = data[11:11 + w*h*4]
img = Image.new("RGB", (w, h)); px = img.load()
for i in range(w*h):
    a, r, g, b = raw[i*4:i*4+4]
    px[i % w, i // w] = (r, g, b)
img.save(os.path.join(DUMP, f"i_{tag}.png"))

im = img.resize((126, 56), Image.Resampling.BOX)
lines = []
for y in range(im.height):
    line = ""
    for x in range(im.width):
        r, g, b = im.getpixel((x, y))
        if r < 60 and g < 60 and b < 60: c = " "
        elif r > 180 and g > 180 and b > 180: c = "W"
        elif r > 150 and g < 100 and b < 100: c = "R"
        elif g > 120 and r < 100: c = "G"
        elif b > 120 and r < 120 and g < 120: c = "B"
        elif r > 150 and g > 100 and b < 100: c = "O"
        elif r > 120 and b > 150 and g < 120: c = "P"
        elif r > 150 and g > 150 and b < 120: c = "Y"
        elif r > 100 and g > 100 and b > 100: c = "w"
        else: c = "."
        line += c
    lines.append(line.rstrip())
out = os.path.join(DUMP, f"i_{tag}.txt")
open(out, "w", encoding="utf-8").write("\n".join(lines))
print("saved", out)
