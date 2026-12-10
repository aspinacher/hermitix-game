# -*- coding: utf-8 -*-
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

import numpy as np
def save_prev(name, arr, scale=2):
    im = Image.fromarray(arr)
    im = im.resize((im.width*scale, im.height*scale), Image.NEAREST)
    im.save(os.path.join(WORK, "view", name))

for k in (104, 105, 110, 117, 118, 119, 120, 128, 129, 130):
    import glob
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    if cands:
        fr = load_gd(os.path.join(DUMP, cands[0]))
        save_prev(f"map_k{k:03d}.png", fr, 2)
print("saved previews")
# also a_chg first frames preview
for f in ("a_chg001_nb001", "a_chg010_nb000", "a_chg030_nb000", "a_chg054_nb268"):
    p = os.path.join(DUMP, f + ".gd")
    if os.path.exists(p):
        save_prev("chg_" + f + ".png", load_gd(p), 2)
print("saved chg previews")
