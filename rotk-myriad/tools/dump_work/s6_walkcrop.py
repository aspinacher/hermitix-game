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

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    return load_gd(os.path.join(DUMP, cands[0]))

# crop dais + player area from k117..k130, stack vertically with labels, 3x
ks = [117, 118, 119, 120, 121, 122, 123, 124, 125, 126, 127, 128, 129, 130]
crops = []
for k in ks:
    fr = gd(k)
    crops.append(fr[80:240, 96:208])  # y80-240, x96-208 (112x160)
rows = []
for c in crops:
    im = Image.fromarray(c).resize((112*3, 160*3), Image.NEAREST)
    rows.append(np.asarray(im))
# grid 2 cols
H, W = 160*3, 112*3
grid = np.zeros((len(rows)*H//2 if False else ((len(rows)+1)//2)*H, W*2, 3), np.uint8)
for i, r in enumerate(rows):
    yy = (i//2)*H; xx = (i%2)*W
    grid[yy:yy+H, xx:xx+W] = r
Image.fromarray(grid).save(os.path.join(WORK, "view", "walk_grid_k117_130.png"))

# diff heat between consecutive in 119..128
dimgs = []
for a, b in [(119,120),(120,121),(121,122),(122,123),(123,124),(124,125),(125,126),(126,127),(127,128)]:
    d = np.any(gd(a) != gd(b), axis=2)
    im = np.zeros((240,256,3), np.uint8); im[d] = (255,60,60)
    im2 = Image.fromarray(im[80:240, 96:208]).resize((112*3,160*3), Image.NEAREST)
    dimgs.append(np.asarray(im2))
grid2 = np.zeros(((len(dimgs)+1)//2*480, 672, 3), np.uint8)
for i, r in enumerate(dimgs):
    grid2[(i//2)*480:(i//2)*480+480, (i%2)*336:(i%2)*336+336] = r
Image.fromarray(grid2).save(os.path.join(WORK, "view", "walk_diffs.png"))
print("saved walk grids")
