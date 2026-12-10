# -*- coding: utf-8 -*-
"""s12_bluecc.py — 蓝色像素连通域分离 + 玩家小区域接触表"""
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

def components(mask, X0, Y0):
    seen = np.zeros_like(mask, bool)
    out = []
    ys, xs = np.nonzero(mask)
    for y0, x0 in zip(ys, xs):
        if seen[y0, x0]: continue
        stack = [(y0, x0)]; seen[y0, x0] = True; pts = []
        while stack:
            cy, cx = stack.pop(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy+dy, cx+dx
                    if 0 <= ny < mask.shape[0] and 0 <= nx < mask.shape[1] and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; stack.append((ny, nx))
        ys2 = [p[0] for p in pts]; xs2 = [p[1] for p in pts]
        out.append((min(xs2)+X0, min(ys2)+Y0, max(xs2)+X0, max(ys2)+Y0, len(pts)))
    return sorted(out, key=lambda c: -c[4])

X0, Y0, X1, Y1 = 140, 108, 192, 172
print("蓝色连通域（区域 x140-192,y108-172）:")
for k in (110, 119, 120, 128, 129, 136, 144, 121):
    reg = gd(k)[Y0:Y1, X0:X1].astype(int)
    r, g, b = reg[..., 0], reg[..., 1], reg[..., 2]
    blue = (b - np.maximum(r, g)) > 40
    print(f"  k{k}: {components(blue, X0, Y0)}")

# 玩家小区域接触表 x154-180, y136-162 (26x26) 12x，两列六行
PX0, PY0, PX1, PY1 = 154, 136, 180, 162
Z = 12
ks = [110, 119, 120, 128, 129, 136, 111, 121, 122, 127, 118, 144]
cells = []
for k in ks:
    c = gd(k)[PY0:PY1, PX0:PX1]
    im = Image.fromarray(c).resize(((PX1-PX0)*Z, (PY1-PY0)*Z), Image.NEAREST)
    cells.append(np.asarray(im))
cols = []
for ci in range(2):
    col = np.concatenate([cells[ri*2+ci] for ri in range(6)], axis=0)
    cols.append(col)
sep = np.full((cols[0].shape[0], 12, 3), 255, np.uint8)
sheet = np.concatenate([cols[0], sep, cols[1]], axis=1)
Image.fromarray(sheet).save(os.path.join(WORK, "view", "player_zoom_sheet.png"))
print("saved view/player_zoom_sheet.png  rows(左列):", ks[:6], " rows(右列):", ks[6:])
