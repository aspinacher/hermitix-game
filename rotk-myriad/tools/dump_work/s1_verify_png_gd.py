# -*- coding: utf-8 -*-
import os, struct
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return w, h, px

files = sorted(os.listdir(DUMP))
def names(p): return [f for f in files if f.startswith(p)]

print("png_ files:", ",".join(names("png_")))
print("nt_ files:", ",".join(names("nt_")))
print("pal_ files:", ",".join(names("pal_")))
print("chr_ files:", ",".join(names("chr_")))
print("i_ gd:", ",".join(f for f in files if f.startswith("i_") and f.endswith(".gd")))
ab, ac = names("a_bright"), names("a_chg")
print("a_bright:", len(ab), ab[0], "->", ab[-1])
print("a_chg:", len(ac), ac[0], "->", ac[-1])

print("\n== PNG vs GD verify (all pairs) ==")
for pn in names("png_"):
    base = pn[4:-4]
    for cand in ("f_" + base + ".gd", "a_" + base + ".gd", base + ".gd"):
        gp = os.path.join(DUMP, cand)
        if os.path.exists(gp):
            break
    else:
        print(pn, "-> NO GD PAIR"); continue
    w, h, px = load_gd(gp)
    im = Image.open(os.path.join(DUMP, pn)).convert("RGBA")
    arr = np.asarray(im)
    if im.size != (w, h):
        print(f"{pn}: SIZE MISMATCH gd={w}x{h} png={im.size}"); continue
    d = {}
    for tag, rgb in (("BGR", px[..., [2,1,0]]), ("RGB", px[..., [0,1,2]])):
        d[tag] = float(np.any(rgb != arr[..., :3], axis=2).mean()) * 100
    da = float(np.any(px[..., 3:4] != arr[..., 3:4], axis=2).mean()) * 100
    print(f"{pn} <- {cand}: BGRmis={d['BGR']:.4f}% RGBmis={d['RGB']:.4f}% alphamis={da:.4f}% pngA0={int((arr[...,3]==0).sum())} gdA={sorted(set(px[...,3].ravel().tolist()))[:4]}")

print("\n== gd size check ==")
bad = []
for f in files:
    if f.endswith(".gd"):
        w, h, px = load_gd(os.path.join(DUMP, f))
        if (w, h) != (256, 240): bad.append((f, w, h))
print("non-256x240 gd:", bad if bad else "none (all 256x240)")

print("\n== unique color count per f_ frame ==")
for f in names("f_"):
    w, h, px = load_gd(os.path.join(DUMP, f))
    rgb = px[..., [2,1,0]].reshape(-1, 3)
    uc = np.unique(rgb.view([("", np.uint8)]*3))
    print(f, "colors=", len(uc))
