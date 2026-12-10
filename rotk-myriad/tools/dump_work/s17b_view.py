# -*- coding: utf-8 -*-
"""s17b_view.py - k122 底部框区域 3x 视图 + 边框逐行白像素剖面"""
import os, struct
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

k122 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k122_"):
        k122 = load_gd(os.path.join(DUMP, f))

reg = k122[130:236, 0:200]
im = Image.fromarray(reg).resize((200*3, 106*3), Image.NEAREST)
im.save(os.path.join(WORK, "view", "palace_dialog_region_3x.png"))

white = np.all(reg >= 250, axis=2)
print("行y: 白像素数(仅x0-199)  [130..152]")
for i in range(0, 23):
    print(f"  y{130+i}: {int(white[i].sum())}")
print("  ...")
for i in range(84, 106):
    print(f"  y{130+i}: {int(white[i].sum())}")
print("列x: 白像素数  [0..24]")
wc = white.sum(axis=0)
for x in range(0, 25):
    print(f"  x{x}: {int(wc[x])}")
