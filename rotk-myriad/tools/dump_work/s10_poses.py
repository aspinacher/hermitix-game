# -*- coding: utf-8 -*-
"""s10_poses.py — 玩家区姿态枚举与 8x 接触表
区域A(候选行走小人): x150-184, y115-164 (35x50)
区域B(台座人物):     x118-158, y85-125 (41x41)
对 k110..k145 每帧取区域A的 hash 分组 → 打印姿态分组；并把各姿态首帧 8x 拼接触表。
"""
import os, struct, hashlib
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

AX0, AY0, AX1, AY1 = 150, 115, 185, 165   # 区域A
groups = {}
order = []
for k in range(110, 146):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    if not cands: continue
    reg = gd(k)[AY0:AY1, AX0:AX1]
    h = hashlib.md5(reg.tobytes()).hexdigest()[:8]
    if h not in groups:
        groups[h] = []; order.append(h)
    groups[h].append(k)

print("区域A (x150-184,y115-164) 姿态分组:")
for h in order:
    ks = groups[h]
    print(f"  {h}: {ks}")

# 接触表：每组代表帧，区域A 8x + 区域B 8x 并排
Z = 8
cells = []
labels = []
for h in order:
    k = groups[h][0]
    a = gd(k)[AY0:AY1, AX0:AX1]
    b = gd(k)[85:125, 118:158]
    ca = np.asarray(Image.fromarray(a).resize((a.shape[1]*Z, a.shape[0]*Z), Image.NEAREST))
    cb = np.asarray(Image.fromarray(b).resize((b.shape[1]*Z, b.shape[0]*Z), Image.NEAREST))
    Hm = max(ca.shape[0], cb.shape[0])
    pad = lambda c: np.pad(c, ((0, Hm - c.shape[0]), (0, 0), (0, 0)), constant_values=30)
    row = np.concatenate([pad(ca), np.full((Hm, 8, 3), 255, np.uint8), pad(cb)], axis=1)
    cells.append(row); labels.append(k)
W = max(c.shape[1] for c in cells)
H = sum(c.shape[0] + 6 for c in cells)
sheet = np.zeros((H, W, 3), np.uint8); sheet[...] = 30
y = 0
for c, k in zip(cells, labels):
    sheet[y:y+c.shape[0], :c.shape[1]] = c
    y += c.shape[0] + 6
Image.fromarray(sheet).save(os.path.join(WORK, "view", "poses_sheet_8x.png"))
print("saved view/poses_sheet_8x.png  labels(k):", labels)