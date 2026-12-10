# -*- coding: utf-8 -*-
"""s20_fix2pose.py - 修正：行走姿态只有 2 个（P1/P2），A==B、C==D（框内逐位同）
重做 player_real_1x.png (32x16 两帧) + player_real_4x.png (128x64)。
并定位 k119 vs k120 框外差异来源（NPC 手臂/其他）。
"""
import os, struct, json
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
ASSETS = os.path.join(ROOT, "game", "assets")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    return load_gd(os.path.join(DUMP, cands[0]))

X0, Y0, W, H = 160, 140, 16, 16
bg = gd(118)[Y0:Y0+H, X0:X0+W]

def extract(k):
    fr = gd(k)[Y0:Y0+H, X0:X0+W]
    m = np.any(fr != bg, axis=2)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = fr
    out[..., 3] = np.where(m, 255, 0)
    return out, m, fr

# 旧 4 姿态两两等价验证
a, ma, fra = extract(110); b, mb, frb = extract(111)
c, mc, frc = extract(119); d, md, frd = extract(120)
print("A(k110)==B(k111):", np.array_equal(a, b), " C(k119)==D(k120):", np.array_equal(c, d))

# 2 姿态重提取（P1=k110 代表含 k111/128/145/152/153/160/169...；P2=k119 代表含 k120/129/130/136/137/144...）
frames = []
report = {"box": [X0, Y0, W, H], "bg_frame": 118, "sheet_order": ["P1", "P2"], "poses": {}}
for name, ks in (("P1", [110, 111, 128, 145, 152, 153, 160, 169, 187, 195, 212, 229, 254]),
                 ("P2", [119, 120, 129, 130, 136, 137, 144, 161, 178, 196, 203, 211, 220, 238, 246])):
    outs = [extract(k)[0] for k in ks]
    ident = all(np.array_equal(o, outs[0]) for o in outs[1:])
    out, m, fr = extract(ks[0])
    comp = bg.copy(); comp[m] = fr[m]
    mism = int(np.any(comp != fr, axis=2).sum())
    colors = sorted(set(map(tuple, fr[m].tolist())))
    report["poses"][name] = {"frames": ks, "multi_frame_identical": bool(ident),
                             "sprite_px": int(m.sum()), "colors": [list(x) for x in colors],
                             "composite_mismatch": mism}
    print(f"{name} {ks}: 一致={ident} px={int(m.sum())} 合成不匹配={mism} 色={colors}")
    frames.append(out)

sheet = np.concatenate(frames, axis=1)
im1 = Image.fromarray(sheet, "RGBA")
p1 = os.path.join(ASSETS, "player_real_1x.png"); im1.save(p1)
p4 = os.path.join(ASSETS, "player_real_4x.png")
im1.resize((im1.width*4, im1.height*4), Image.NEAREST).save(p4)
print("regenerated:", p1, im1.size, ";", p4)

# 框外差异定位 k119 vs k120
f119, f120 = gd(119), gd(120)
d = np.any(f119 != f120, axis=2)
d[Y0:Y0+H, X0:X0+W] = False  # 排除玩家框
ys, xs = np.nonzero(d)
print("k119 vs k120 框外 diffpx =", int(d.sum()))
if d.sum():
    # 连通域
    seen = np.zeros_like(d, bool); blobs = []
    for y0, x0 in zip(ys, xs):
        if seen[y0, x0]: continue
        stack = [(y0, x0)]; seen[y0, x0] = True; pts = []
        while stack:
            cy, cx = stack.pop(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy+dy, cx+dx
                    if 0 <= ny < 240 and 0 <= nx < 256 and d[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; stack.append((ny, nx))
        ys2 = [p[0] for p in pts]; xs2 = [p[1] for p in pts]
        blobs.append((min(xs2), min(ys2), max(xs2), max(ys2), len(pts)))
    blobs.sort(key=lambda b: -b[4])
    print("top blobs (x0,y0,x1,y1,n):", blobs[:6])

with open(os.path.join(WORK, "player_extract_report.json"), "w") as fh:
    json.dump(report, fh, indent=1)
print("player_extract_report.json updated")
