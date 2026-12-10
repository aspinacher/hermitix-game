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

probes = ["f_01_title", "f_09_story_1", "f_12_story_4", "a_chg001_nb001", "a_bright_k104_nb217", "a_bright_k180_nb302"]
for base in probes:
    gname = base + ".gd" if base.startswith(("f_", "a_")) else "f_" + base + ".gd"
    gp = os.path.join(DUMP, gname)
    w, h, gd = load_gd(gp)
    pn = None
    for cand in (base + ".png", "png_" + base[2:] + ".png"):
        p2 = os.path.join(DUMP, cand)
        if os.path.exists(p2): pn = p2; break
    rgb = gd[..., :3].astype(int)
    nonbg = (rgb[..., 0] != rgb[..., 1]) | (rgb[..., 1] != rgb[..., 2])
    nonb = np.abs(rgb[..., 0] - rgb[..., 2])
    yx = np.unravel_index(np.argmax(nonb), nonb.shape)
    print(f"== {base} nonGrayPx={int(nonbg.sum())} b0_vs_b2max={int(nonb.max())} at(y,x)={yx}")
    if pn:
        arr = np.asarray(Image.open(pn).convert("RGBA")).astype(int)
        print("   gd@maxdiff:", gd[yx].tolist(), " png@maxdiff:", arr[yx].tolist())
        d1 = np.any(gd[..., [2,1,0]] != arr[..., :3], axis=2)
        d2 = np.any(gd[..., [0,1,2]] != arr[..., :3], axis=2)
        print(f"   BGRtag_match={100*(1-d1.mean()):.2f}%  RGBtag_match={100*(1-d2.mean()):.2f}%  both_match={100*(1-(d1|d2).mean()):.2f}%")
    for (yy, xx) in [(12, 12), (120, 64), (216, 128)]:
        line = f"   ({yy},{xx}) gd={gd[yy,xx].tolist()}"
        if pn: line += f" png={arr[yy,xx].tolist()}"
        print(line)
    uc = np.unique(gd[..., :3].reshape(-1, 3), axis=0)
    print("   uniqueColors=", len(uc), " sample:", [tuple(int(v) for v in c) for c in uc[:8]])
