
# -*- coding: utf-8 -*-
import json, os, glob
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
with open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8") as f:
    d = json.load(f)
ts = d["tileset"]; lay = d["layout"]; att = d["attrs"]
print("tileset n:", len(ts), "| layout cells:", len(lay), "| cell0 shape:", len(lay[0]), len(lay[0][0]))
t0 = ts[0]
print("tile0 id:", t0["id"], "tiles:", t0["tiles"], "chr[0][:8]:", t0["chr"][0][:8])

NCOL, NROW = 128, 32
tmap = {t["id"]: t for t in ts}
ids = set(); blank_cells = 0
for c in range(NCOL):
    for r in range(NROW):
        cell = lay[c*NROW + r]
        for ty in range(8):
            for tx in range(8):
                ids.add(cell[ty][tx])
tsids = set(tmap.keys())
print("ref ids:", len(ids), "min:", min(ids), "max:", max(ids),
      "| missing:", sorted(ids - tsids)[:5], "| unused:", len(tsids - ids))

blank_tiles = 0; mixed = 0; blank_quad = 0; attrs_nonzero = 0; attr_vals = set()
for t in ts:
    ch = t["chr"]  # [4][16]
    b = [all(v == 0 for v in q) for q in ch]
    blank_quad += sum(b)
    if all(b): blank_tiles += 1
    elif any(b): mixed += 1
print("tiles all-blank: %d/%d = %.2f%% | mixed tiles: %d | blank quadrants: %d/%d = %.2f%%"
      % (blank_tiles, len(ts), blank_tiles/len(ts)*100, mixed, blank_quad, len(ts)*4, blank_quad/(len(ts)*4)*100))
placed = 0; placed_blank = 0
for c in range(NCOL):
    for r in range(NROW):
        cell = lay[c*NROW + r]
        for ty in range(8):
            for tx in range(8):
                placed += 1
                if all(v == 0 for v in tmap[cell[ty][tx]]["chr"][0]) and \
                   all(v == 0 for v in tmap[cell[ty][tx]]["chr"][1]) and \
                   all(v == 0 for v in tmap[cell[ty][tx]]["chr"][2]) and \
                   all(v == 0 for v in tmap[cell[ty][tx]]["chr"][3]):
                    placed_blank += 1
                a = att[c*NROW + r][ty][tx]
                if a: attrs_nonzero += 1; attr_vals.add(a)
print("placed tiles:", placed, "placed all-blank: %d = %.2f%%" % (placed_blank, placed_blank/placed*100))
print("attrs nonzero:", attrs_nonzero, "/", placed, "distinct attr vals:", len(attr_vals), sorted(attr_vals)[:16])

# tstd2 reference colors
ref = os.path.join(ROOT, "reference", "tstd2", "map.png")
im = Image.open(ref)
th = Image.open(os.path.join(ROOT, "reference", "tstd2", "map_thumb.png"))
print("tstd2 map.png:", im.size, im.mode, "| map_thumb:", th.size, th.mode)
im2 = im.convert("RGBA"); bg = Image.new("RGBA", im2.size, (255,255,255,255))
small = Image.alpha_composite(bg, im2).convert("RGB").resize((512, 406), Image.BOX)
arr = np.asarray(small).reshape(-1,3)
ucols, ucnt = np.unique(arr, axis=0, return_counts=True)
o = np.argsort(-ucnt)[:16]
print("tstd2 top colors:")
for i in o:
    print("  ", tuple(int(x) for x in ucols[i]), round(float(ucnt[i])/arr.shape[0]*100, 2))

# ROM frame palette reference
gd = sorted(glob.glob(os.path.join(ROOT, "tools", "dump", "a_bright_k*.gd")))
print("gd frames:", len(gd))
raw = open(gd[0], "rb").read()
print("frame0:", os.path.basename(gd[0]), "bytes:", len(raw), "expect:", 11+256*240*4)
px = np.frombuffer(raw[11:11+256*240*4], dtype=np.uint8).reshape(240,256,4)
rgb = px[...,1:4].reshape(-1,3)
uc, un = np.unique(rgb, axis=0, return_counts=True)
keep = un >= 8
print("unique colors:", len(uc), "| count>=8:", int(keep.sum()))
sel = np.argsort(-un[keep])[:24]
for j in sel:
    print("  ", tuple(int(x) for x in uc[keep][j]), int(un[keep][j]))
