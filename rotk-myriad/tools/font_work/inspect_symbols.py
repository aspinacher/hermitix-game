# -*- coding: utf-8 -*-
"""符号区勘察：cm 低段索引、缺口语料格的形状、系统字体清点。只读。"""
import json, os, sys, glob

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")

import numpy as np
from PIL import Image

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
low = [(i, cm[i]) for i in sorted(cm) if i < 0x100]
print("cm indices < 0x100 (%d):" % len(low))
print(" ".join("%d=%s" % (i, ch) for i, ch in low))

img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
arr = np.array(img.convert("L"))
cols = img.size[0] // 11
def cell(idx):
    r, c = idx // cols, idx % cols
    return arr[r*11:(r+1)*11, c*11:(c+1)*11]
def art(idx):
    b = cell(idx)
    return "\n".join("".join("#" if v else "." for v in row) for row in (b != 0))

# 语料缺口的非 F 区代表格形状
probe = [0x16, 0x17, 0x1e, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80, 0x9b, 0x9c, 0xc4, 0xc9, 0xce, 0xd9, 0xdb]
for idx in probe:
    print("cell 0x%X:" % idx)
    print(art(idx))

# F 区语料缺口格形状
fcorpus = [i for i in range(0x100, 0xB2F) if i % 16 == 15]
print("F-region cells 0x100-0xB2E total:", len(fcorpus))

# 系统字体清点
fonts = ["mingliu.ttc", "mingliub.ttc", "msjh.ttc", "msjhbd.ttc", "simsun.ttc", "simhei.ttf",
         "msyh.ttc", "msyhbd.ttc", "kaiu.ttf", "simkai.ttf", "simfang.ttf", "consola.ttf",
         "arial.ttf", "msgothic.ttc", "meiryo.ttc", "YuGothM.ttc"]
w = os.environ.get("WINDIR", "C:\\Windows")
avail = []
for f in fonts:
    p = os.path.join(w, "Fonts", f)
    if os.path.exists(p):
        avail.append(p)
print("available fonts:")
for p in avail: print(" ", p)
