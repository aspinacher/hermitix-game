
# -*- coding: utf-8 -*-
import os, glob
import numpy as np
from PIL import Image
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
im = Image.open(os.path.join(ROOT, "reference", "tstd2", "map.png")).convert("RGB")
small = im.resize((800, 634), Image.BOX)
arr = np.asarray(small).reshape(-1, 3)
uc, un = np.unique(arr, axis=0, return_counts=True)
print("tstd2 distinct colors (800x634):", len(uc))
o = np.argsort(-un)[:40]
for i in o:
    print("  ", tuple(int(x) for x in uc[i]), round(float(un[i])/arr.shape[0]*100, 2))
# greens / browns / light colors specifically
print("green-ish (g>r and g>b):")
gm = (uc[:,1].astype(int) > uc[:,0].astype(int)+20) & (uc[:,1].astype(int) > uc[:,2].astype(int)+20)
for j in np.argsort(-un[gm])[:8]:
    print("  ", tuple(int(x) for x in uc[gm][j]), round(float(un[gm][j])/arr.shape[0]*100,2))
print("brown/tan-ish (r>g>b):")
bm = (uc[:,0].astype(int) > uc[:,1].astype(int)+15) & (uc[:,1].astype(int) > uc[:,2].astype(int)+15)
for j in np.argsort(-un[bm])[:8]:
    print("  ", tuple(int(x) for x in uc[bm][j]), round(float(un[bm][j])/arr.shape[0]*100,2))
print("light-ish (all>=200):")
lm = (uc[:,0]>=200)&(uc[:,1]>=200)&(uc[:,2]>=200)
for j in np.argsort(-un[lm])[:8]:
    print("  ", tuple(int(x) for x in uc[lm][j]), round(float(un[lm][j])/arr.shape[0]*100,2))
print("dark-blue-ish (b>r+40 and b>g+40):")
dm = (uc[:,2].astype(int) > uc[:,0].astype(int)+40) & (uc[:,2].astype(int) > uc[:,1].astype(int)+40)
for j in np.argsort(-un[dm])[:8]:
    print("  ", tuple(int(x) for x in uc[dm][j]), round(float(un[dm][j])/arr.shape[0]*100,2))
# union palette across gd frames
tot = {}
for f in sorted(glob.glob(os.path.join(ROOT, "tools", "dump", "a_bright_k*.gd")))[:157]:
    raw = open(f, "rb").read()
    px = np.frombuffer(raw[11:11+256*240*4], dtype=np.uint8).reshape(-1,4)[:,1:4]
    for c in np.unique(px, axis=0):
        k = tuple(int(x) for x in c)
        tot[k] = tot.get(k, 0) + 1
print("gd union palette size:", len(tot))
blues = {k:v for k,v in tot.items() if k[2] > k[0]+40 and k[2] > k[1]+40}
greens = {k:v for k,v in tot.items() if k[1] > k[0]+30 and k[1] > k[2]+30}
print("gd blues:", sorted(blues.items(), key=lambda kv:-kv[1])[:8])
print("gd greens:", sorted(greens.items(), key=lambda kv:-kv[1])[:8])
