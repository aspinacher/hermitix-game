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

_cache = {}
def gd(k):
    if k in _cache: return _cache[k]
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    fr = load_gd(os.path.join(DUMP, cands[0]))
    _cache[k] = fr
    return fr

# player-region crops across walk windows, 4x, one row per window
wins = [(117,118,119,120,121,122), (126,127,128,129,130,131), (135,136,137,138,139,140)]
Y0, Y1, X0, X1 = 100, 168, 144, 200
rows = []
for wdw in wins:
    cells = []
    for k in wdw:
        c = gd(k)[Y0:Y1, X0:X1]
        im = Image.fromarray(c).resize(((X1-X0)*4, (Y1-Y0)*4), Image.NEAREST)
        cells.append(np.asarray(im))
    row = np.concatenate(cells, axis=1)
    rows.append(row)
    sep = np.full((8, row.shape[1], 3), 255, np.uint8)
    rows.append(sep)
grid = np.concatenate(rows[:-1], axis=0)
Image.fromarray(grid).save(os.path.join(WORK, "view", "player_region_4x.png"))

# scroll estimation between consecutive frames (exclude diff regions)
def est_shift(a, b):
    d = np.any(a != b, axis=2)
    # dilate diff mask by 8 to exclude player surroundings
    m = d.copy()
    for _ in range(8):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    best = (0, 0, -1)
    for dy in range(-36, 37):
        for dx in range(-36, 37):
            bs = np.roll(np.roll(b, dy, axis=0), dx, axis=1)
            agree = (np.logical_and(~m, np.all(a == bs, axis=2))).sum()
            tot = (~m).sum()
            sc = agree / tot
            if sc > best[2]: best = (dy, dx, sc)
    return best

print("== camera scroll estimates (dy,dx,agreement) ==")
for a, b in [(118,119),(119,120),(120,121),(121,122),(122,123),(126,127),(127,128),(128,129),(129,130),(130,131)]:
    dy, dx, sc = est_shift(gd(a), gd(b))
    print(f"  k{a}->k{b}: dy={dy} dx={dx} agree={sc*100:.1f}%")
