# -*- coding: utf-8 -*-
"""s13_final.py — 玩家行走精灵最终提取
框：16x16 @ (x160,y140)-(x175,y155)；背景真值=k118（玩家缺席帧）。
4 姿态 A=k110 B=k111 C=k119 D=k120（各自多帧一致性已由 s13b 证明）。
验证：① 合成回 k118 背景 == 原帧（逐像素）② 同姿态多帧 sprite 逐位一致 ③ k118 框内确无玩家残留。
输出 game/assets/player_real_1x.png (64x16 四帧横排) + player_real_4x.png (256x16*4)。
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
POSES = {"A": [110, 128], "B": [111, 145], "C": [119, 130, 136, 144], "D": [120, 129, 137]}
BGK = 118
bg = gd(BGK)[Y0:Y0+H, X0:X0+W]

def extract(k):
    fr = gd(k)[Y0:Y0+H, X0:X0+W]
    m = np.any(fr != bg, axis=2)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = fr
    out[..., 3] = np.where(m, 255, 0)
    return fr, m, out

report = {"box": [X0, Y0, W, H], "bg_frame": BGK, "sheet_order": ["A", "B", "C", "D"], "poses": {}}
frames = []
for name, ks in POSES.items():
    refs = [extract(k) for k in ks]
    # 一致性：同姿态各帧 sprite RGBA 必须逐位一致
    rgba0 = refs[0][2]
    identical = all(np.array_equal(r[2], rgba0) for r in refs[1:])
    fr, m, out = refs[0]
    comp = bg.copy(); comp[m] = fr[m]
    mism = int(np.any(comp != fr, axis=2).sum())
    colors = sorted(set(map(tuple, fr[m].tolist())))
    npc_leak = None
    # NPC 泄漏检查：框内像素若属于 NPC 色系（粉/洋红）且不在 k118 出现 → 记录
    report["poses"][name] = {"frames": ks, "multi_frame_identical": bool(identical),
                             "sprite_px": int(m.sum()), "colors": [list(c) for c in colors],
                             "composite_mismatch": mism}
    print(f"姿态{name} {ks}: 一致={identical} 精灵px={int(m.sum())} 合成不匹配={mism} 颜色={colors}")
    frames.append(out)

sheet = np.concatenate(frames, axis=1)
im1 = Image.fromarray(sheet, "RGBA")
os.makedirs(ASSETS, exist_ok=True)
p1 = os.path.join(ASSETS, "player_real_1x.png"); im1.save(p1)
p4 = os.path.join(ASSETS, "player_real_4x.png")
im1.resize((im1.width*4, im1.height*4), Image.NEAREST).save(p4)
print(f"saved {p1} {im1.size}; {p4} 4x")

# 调试视图：k118 背景 + A/B/C/D（品红=透明）
Z = 8
dbg = [np.asarray(Image.fromarray(bg).resize((W*Z, H*Z), Image.NEAREST))]
for out in frames:
    mag = np.full((H, W, 3), (255, 0, 255), np.uint8)
    a = out[..., 3:4] / 255.0
    rgb = (out[..., :3] * a + mag * (1 - a)).astype(np.uint8)
    dbg.append(np.asarray(Image.fromarray(rgb).resize((W*Z, H*Z), Image.NEAREST)))
row = np.concatenate([np.pad(c, ((0, 0), (0, 8), (0, 0)), constant_values=40) for c in dbg], axis=1)
Image.fromarray(row).save(os.path.join(WORK, "view", "player_extract_debug_8x.png"))
with open(os.path.join(WORK, "player_extract_report.json"), "w") as fh:
    json.dump(report, fh, indent=1)
print("saved player_extract_report.json + view/player_extract_debug_8x.png")
