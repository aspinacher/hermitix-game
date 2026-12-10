# -*- coding: utf-8 -*-
"""s15_sceneid.py — 找出 a_bright 行走帧（宫殿场景）对应的 f_XX 场景
方法：k118 玩家区颜色指纹 + 全图非黑率 + 与各 f_XX 的像素一致率（整图与静态区）
"""
import os, struct
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
NAMES = ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"]

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

k118 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k118_"):
        k118 = load_gd(os.path.join(DUMP, f))
kcolors = set(map(tuple, k118.reshape(-1, 3).tolist()))
nonblack_k = float(np.any(k118 != 0, axis=2).mean())
print(f"k118: 独特色={len(kcolors)} 非黑率={nonblack_k*100:.1f}%")

print("\nf_XX  独特色  非黑率   与k118一致率(整图)  k118色覆盖")
for i in range(1, 15):
    f = load_gd(os.path.join(DUMP, f"f_{i:02d}_{NAMES[i-1]}.gd"))
    nb = float(np.any(f != 0, axis=2).mean())
    same = float(np.all(f == k118, axis=2).mean())
    fc = set(map(tuple, f.reshape(-1, 3).tolist()))
    cover = len(kcolors & fc) / len(kcolors)
    mark = " <== 候选" if same > 0.5 or (cover > 0.95 and nb > 0.5) else ""
    print(f"f_{i:02d}  {len(fc):5d}  {nb*100:6.1f}%  {same*100:8.2f}%  {cover*100:6.1f}%{mark}")
