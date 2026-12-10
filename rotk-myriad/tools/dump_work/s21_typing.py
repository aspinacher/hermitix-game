# -*- coding: utf-8 -*-
"""s21_typing.py - 底部对话框打字速度：逐帧新增白色连通域（字块）计数
区域 = 框内 x19-172, y147-220；对 k121-143 每帧统计白像素连通域数与 bbox。
"""
import os, struct, json
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    return load_gd(os.path.join(DUMP, cands[0]))

IX0, IY0, IX1, IY1 = 19, 147, 173, 221

def comps(mask):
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
        out.append((min(xs2)+IX0, min(ys2)+IY0, max(xs2)+IX0, max(ys2)+IY0, len(pts)))
    return out

frames = {}
for k in range(121, 144):
    fr = gd(k)[IY0:IY1, IX0:IX1]
    wm = np.all(fr >= 250, axis=2)
    frames[k] = comps(wm)
    sizes = sorted(set((b[2]-b[0]+1, b[3]-b[1]+1) for b in frames[k]))
    print(f"k{k}: 字块={len(frames[k]):2d} 白px={int(wm.sum()):4d} 块尺寸集={sizes[:6]}")

print("\n逐帧新增字块（按位置匹配，新增=上一帧没有的块）:")
for k in range(121, 143):
    if k not in frames or k+1 not in frames: continue
    def key(b): return (b[0], b[1])
    old = {key(b) for b in frames[k]}
    new = [b for b in frames[k+1] if key(b) not in old]
    gone = [b for b in frames[k] if key(b) not in {key(c) for c in frames[k+1]}]
    print(f"  k{k}->k{k+1}: 新增={len(new)} 消失={len(gone)} 新增bbox={[(b[0],b[1],b[2]-b[0]+1,b[3]-b[1]+1) for b in new[:6]]}")

# 打字期窗口聚合（两页打字期：k122-127 与 k131-136）
for a, b in ((122, 127), (131, 136)):
    add = sum(1 for k in range(a, b) if len(frames.get(k+1, [])) > len(frames.get(k, [])))
    print(f"打字期 k{a}-k{b}: 净增字块 {len(frames[b]) - len(frames[a-1]) if a-1 in frames else '?'}")
