# -*- coding: utf-8 -*-
"""解码 FCEUX gui.gdscreenshot 的 GD TrueColor 数据，核验真实渲染帧。"""
import os
from collections import Counter
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
path = os.path.join(ROOT, "tools", "dump", "shot900.gd")
data = open(path, "rb").read()
assert data[:2] == b"\xff\xfe", data[:2].hex()
width = int.from_bytes(data[2:4], "big")
height = int.from_bytes(data[4:6], "big")
truecolor = data[6]
print("GD:", width, height, "truecolor=", truecolor, "bytes=", len(data))
assert width == 256 and height == 240 and truecolor == 1
assert len(data) == 11 + width * height * 4

# libgd truecolor 像素按 4 字节保存：alpha、R、G、B。
pixels = []
raw = data[11:]
for i in range(0, len(raw), 4):
    alpha, r, g, b = raw[i:i+4]
    pixels.append((r, g, b, 255 - min(255, alpha * 2)))
img = Image.frombytes("RGBA", (width, height), b"".join(bytes(p) for p in pixels))
out = os.path.join(ROOT, "tools", "dump", "shot900.png")
img.convert("RGB").save(out)
counts = Counter(img.convert("RGB").getdata())
print("unique RGB:", len(counts))
print("top colors:", counts.most_common(12))
print("saved:", out)
