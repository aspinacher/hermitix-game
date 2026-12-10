# -*- coding: utf-8 -*-
"""检查未覆盖格与已覆盖格的字形重合度（IoU），识别复制字形；顺带统计墨密度。只读。"""
import json, os, sys
import numpy as np
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}

img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
arr = (np.array(img.convert("L")) != 0)
H, W = arr.shape
NC, NR = W // 11, H // 11
TOTAL = NC * NR

def cell_mask(idx):
    r, c = divmod(idx, NC)
    return arr[r*11:(r+1)*11, c*11:(c+1)*11]

covered = sorted(set(cm) | set(ext))
unc = [i for i in range(TOTAL) if i not in set(cm) | set(ext)]

C = np.stack([cell_mask(i).reshape(-1) for i in covered]).astype(np.float32)
sc = C.sum(1)
U = np.stack([cell_mask(i).reshape(-1) for i in unc]).astype(np.float32)
su = U.sum(1)
D = U @ C.T
iou = D / (su[:, None] + sc[None, :] - D + 1e-9)
best = iou.max(1)
bi = iou.argmax(1)

ink = su.astype(int)
print("uncovered total:", len(unc))
print("ink==0 (pure blank):", int((ink == 0).sum()))
print("ink<=1:", int((ink <= 1).sum()))
print("ink<=4:", int((ink <= 4).sum()))
import collections
buckets = collections.Counter()
for b, n in zip(best, ink):
    if n == 0: buckets["blank"] += 1
    elif b >= 0.99: buckets["dup>=0.99"] += 1
    elif b >= 0.90: buckets["0.90-0.99"] += 1
    elif b >= 0.75: buckets["0.75-0.90"] += 1
    elif b >= 0.60: buckets["0.60-0.75"] += 1
    else: buckets["<0.60"] += 1
print("best-covered-IoU buckets:", dict(buckets))

print("\n--- uncovered cells with best covered-IoU >= 0.85 (dup candidates) ---")
n = 0
for k, i in enumerate(unc):
    if best[k] >= 0.85 and ink[k] > 4:
        print("idx %d (0x%X) ink=%d  best=%.3f -> covered idx %d char '%s'" % (i, i, ink[k], best[k], covered[bi[k]], cm.get(covered[bi[k]], ext.get(covered[bi[k]], "?"))))
        n += 1
print("count:", n)

print("\n--- 27 ext cells: best covered-glyph match ---")
for i in sorted(ext):
    m = cell_mask(i).reshape(-1).astype(np.float32)
    d = C @ m
    v = d / (sc + m.sum() - d + 1e-9)
    k = int(v.argmax())
    print("ext idx %d (0x%X) '%s': best covered %.3f at %d '%s'" % (i, i, ext[i], v[k], covered[k], cm.get(covered[k], ext.get(covered[k], "?"))))

print("\n--- 7 corpus chars in cm values? ---")
for ch in "了成兵勝武伍非":
    at = [i for i, v in cm.items() if v == ch]
    print(ch, "in cm at", at)
print("\n--- 27 ext chars in cm values? ---")
for ch in sorted(set(ext.values())):
    at = [i for i, v in cm.items() if v == ch]
    print(ch, "in cm at", at)

print("\n--- ink density of uncovered by region ---")
regions = {"0x00-0x3F": range(0, 0x40), "0x40-0x8F": range(0x40, 0x90), "0x90-0xFF": range(0x90, 0x100), "0x100+": range(0x100, TOTAL)}
for name, rg in regions.items():
    sel = [k for k, i in enumerate(unc) if i in rg]
    if sel:
        print(name, "cells:", len(sel), "blank:", int((ink[sel] == 0).sum()), "mean ink(nonblank): %.1f" % (ink[sel][ink[sel] > 0].mean() if (ink[sel] > 0).any() else 0))
