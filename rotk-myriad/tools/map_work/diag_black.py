
# -*- coding: utf-8 -*-
import json, os
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
with open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8") as f:
    d = json.load(f)
lay = d["layout"]; NROW = 32; NCOL = 128

# blank quad flags per tile
blankq = {}
for t in d["tileset"]:
    blankq[t["id"]] = [all(v == 0 for v in q) for q in t["chr"]]
tiles_with_blank = {k: v for k, v in blankq.items() if any(v)}
print("tileset tiles having >=1 blank quadrant:", len(tiles_with_blank))
nq = sum(sum(v) for v in blankq.values())
print("blank quadrants in tileset:", nq)

# expected black blocks from placements
placed_q = 0
per_tile_placed = {}
for c in range(NCOL):
    for r in range(NROW):
        cell = lay[c * NROW + r]
        for ty in range(8):
            for tx in range(8):
                tid = cell[ty][tx]
                placed_q += sum(blankq[tid])
                per_tile_placed[tid] = per_tile_placed.get(tid, 0) + 1
print("placed blank quadrants:", placed_q, "-> expected black px:", placed_q * 256)

# actual black from saved PNG
im = Image.open(os.path.join(ROOT, "tools", "map_work", "world_map_render.png"))
a = np.asarray(im)
print("PNG mode:", im.mode, "shape:", a.shape, "unique:", np.unique(a)[:8])
blk = (a == 4)
print("actual black px:", int(blk.sum()))
ys, xs = np.nonzero(blk)
b8 = (ys // 8).astype(np.int64) * 2048 + (xs // 8)   # 8x8 block id
ub, cnt = np.unique(b8, return_counts=True)
print("distinct 8x8 black blocks:", len(ub), "| block sizes histogram:", np.bincount(cnt).tolist()[:6])
# do blocks align to 16x16 quadrants?
qy = ub // 1024; qx = ub % 1024
print("sample black block coords (x,y of block):", list(zip((qx[:6]*8).tolist(), (qy[:6]*8).tolist())))
# check quadrant alignment: block index within 16x16 tile
within = (ub % 1024) % 2 + 2 * ((ub // 1024) % 2)   # qx%2 + (qy%2)*2
print("alignment within 16x16 (should be all 4 combos if whole quads):", np.bincount(within, minlength=4).tolist())
