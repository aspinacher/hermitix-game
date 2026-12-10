# -*- coding: utf-8 -*-
"""s9_diffbbox.py — 行走窗相邻帧差分连通域 bbox（搞清大差异到底是什么在动）"""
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

def blobs(mask, minpx=8):
    seen = np.zeros_like(mask, bool)
    out = []
    H, W = mask.shape
    ys, xs = np.nonzero(mask)
    for y0, x0 in zip(ys, xs):
        if seen[y0, x0]: continue
        stack = [(y0, x0)]; seen[y0, x0] = True; pts = []
        while stack:
            cy, cx = stack.pop(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy+dy, cx+dx
                    if 0 <= ny < H and 0 <= nx < W and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; stack.append((ny, nx))
        if len(pts) >= minpx:
            ys2 = [p[0] for p in pts]; xs2 = [p[1] for p in pts]
            out.append((min(xs2), min(ys2), max(xs2), max(ys2), len(pts)))
    return sorted(out, key=lambda c: -c[4])

for a, b in [(118,119),(119,120),(120,121),(121,122),(127,128),(128,129),(129,130),(130,131),(136,137),(137,138),(138,139),(139,140)]:
    d = np.any(gd(a) != gd(b), axis=2)
    bl = blobs(d)
    print(f"k{a}->k{b} diffpx={int(d.sum())} blobs={[(x0,y0,x1,y1,n) for x0,y0,x1,y1,n in bl[:8]]}")
