# -*- coding: utf-8 -*-
"""s13b_diag.py — 玩家框精确切分诊断
1) k119 vs k118 在 x156-180 的逐行差异计数（定位玩家顶行/NPC干扰行）
2) 各姿态的多个出现帧互相验证 mask 一致性（背景稳定性）
"""
import os, struct
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    return load_gd(os.path.join(DUMP, cands[0]))

bg = gd(118)
print("== k119 vs k118 逐行差异 (x156-180) ==")
d = np.any(gd(119)[128:162, 156:180] != bg[128:162, 156:180], axis=2)
for i, row in enumerate(d):
    y = 128 + i
    n = int(row.sum())
    if n:
        xs = (np.nonzero(row)[0] + 156).tolist()
        print(f"  y{y}: {n:2d}  x={xs}")

print("\n== 同姿态多帧 mask 一致性 (x158-178, y136-158) ==")
POSE_FRAMES = {"A": [110, 128], "B": [111, 145], "C": [119, 136, 144, 130], "D": [120, 137, 129]}
for name, ks in POSE_FRAMES.items():
    base = None
    ok = True
    for k in ks:
        fr = gd(k)[136:158, 158:178]
        m = np.any(fr != bg[136:158, 158:178], axis=2)
        if base is None:
            base = (m, fr, k)
        else:
            same = np.array_equal(base[0], m)
            if not same:
                ok = False
                print(f"  {name} k{k} vs k{base[2]}: mask 不一致 diffpx={int((base[0]^m).sum())}")
    if ok:
        m = base[0]
        ys, xs = np.nonzero(m)
        print(f"  {name} {ks}: 一致  足迹 x{int(xs.min())+158}-{int(xs.max())+158} y{int(ys.min())+136}-{int(ys.max())+136} px={int(m.sum())}")
