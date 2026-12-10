# -*- coding: utf-8 -*-
"""s11_locate.py — 按颜色定位：蓝色玩家 / 粉色 NPC 在 x140-190,y110-170 的逐帧 bbox"""
import os, struct
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")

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

X0, Y0, X1, Y1 = 140, 108, 192, 172
def bbox(mask):
    if not mask.any(): return None
    ys, xs = np.nonzero(mask)
    return (int(xs.min())+X0, int(ys.min())+Y0, int(xs.max())+X0, int(ys.max())+Y0, int(mask.sum()))

# 全序列颜色普查（区域A的独特色）
allc = {}
for k in range(110, 146):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    if not cands: continue
    reg = gd(k)[Y0:Y1, X0:X1].reshape(-1, 3)
    for c in map(tuple, reg.tolist()):
        allc[c] = allc.get(c, 0) + 1
print("区域 x140-192,y108-172 独特色 (rgb, 次数):")
for c, n in sorted(allc.items(), key=lambda kv: -kv[1]):
    print(f"  {c}: {n}")

print("\n逐帧 bbox（蓝: b-max(r,g)>40 ; 粉: r>150,g<120,b>80 且 r-b>30）:")
for k in range(110, 146):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    if not cands: continue
    reg = gd(k)[Y0:Y1, X0:X1].astype(int)
    r, g, b = reg[..., 0], reg[..., 1], reg[..., 2]
    blue = (b - np.maximum(r, g)) > 40
    pink = (r > 150) & (g < 120) & (b > 80) & ((r - b) > 30)
    print(f"  k{k}: blue={bbox(blue)}  pink={bbox(pink)}")
