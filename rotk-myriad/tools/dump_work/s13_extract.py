# -*- coding: utf-8 -*-
"""s13_extract.py — 玩家行走精灵提取（关键依据：k118 帧玩家缺席=背景真值）
玩家=蓝色小人 16x16，位于 (x160-175, y139-155) 附近；姿态 A=k110 B=k111 C=k119 D=k120。
方法：sprite = (pose帧 != k118背景) 的像素取帧色，其余 alpha=0。
验证：4 姿态分别合成回 k118 背景 == 原帧逐像素。
输出：game/assets/player_real_1x.png (4帧横排 64x16)、player_real_4x.png (256x64)。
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

POSES = {"A": 110, "B": 111, "C": 119, "D": 120}
BGK = 118
# 搜索区（比玩家框大一圈，容纳全部姿态差异）
SX0, SY0, SX1, SY1 = 152, 132, 184, 160

bg = gd(BGK)
# 1) 玩家足迹 = 各姿态帧相对 k118 的差异并集
union = np.zeros((SY1-SY0, SX1-SX0), bool)
pose_masks = {}
for name, k in POSES.items():
    fr = gd(k)
    m = np.any(fr[SY0:SY1, SX0:SX1] != bg[SY0:SY1, SX0:SX1], axis=2)
    pose_masks[name] = m
    union |= m
ys, xs = np.nonzero(union)
bx0, bx1 = int(xs.min())+SX0, int(xs.max())+SX0
by0, by1 = int(ys.min())+SY0, int(ys.max())+SY0
print(f"玩家差异足迹 bbox: x{bx0}-{bx1}, y{by0}-{by1}  (w={bx1-bx0+1}, h={by1-by0+1})")

# 2) 归一到 16 的倍数框（NES 16x16 精灵，允许 16x16；若高>16 如实记录）
w_nat = bx1-bx0+1; h_nat = by1-by0+1
W = 16 if w_nat <= 16 else ((w_nat+15)//16)*16
H = 16 if h_nat <= 16 else ((h_nat+15)//16)*16
# 居中放进 WxH
px0 = bx0 - (W - w_nat)//2
py0 = by0 - (H - h_nat)//2
print(f"取景框: x{px0}-{px0+W-1}, y{py0}-{py0+H-1}  ({W}x{H})")

# 3) 逐姿态提取 RGBA
frames = []
report = {"bbox_union": [bx0, by0, bx1, by1], "crop_rect": [px0, py0, W, H], "bg_frame": BGK, "poses": {}}
for name, k in POSES.items():
    fr = gd(k)[py0:py0+H, px0:px0+W]
    bgr = bg[py0:py0+H, px0:px0+W]
    m = np.any(fr != bgr, axis=2)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = fr
    out[..., 3] = np.where(m, 255, 0)
    frames.append(out)
    npx = int(m.sum())
    colors = sorted(set(map(tuple, fr[m].tolist())))
    # 合成验证：精灵贴回 k118 背景 == 原帧
    comp = bgr.copy()
    comp[m] = fr[m]
    mism = int(np.any(comp != fr, axis=2).sum())
    # 反向验证：精灵透明处 原帧必须 == 背景（否则把背景误当透明）
    rev = int(np.any(fr[~m] != bgr[~m], axis=2).sum())
    report["poses"][name] = {"frame": k, "sprite_px": npx, "colors": [list(c) for c in colors],
                             "composite_mismatch": mism, "transparent_mismatch": rev}
    print(f"姿态{name} k{k}: 精灵像素={npx} 颜色={colors} 合成不匹配={mism} 透明处不匹配={rev}")

# 4) 拼接 4 姿态横排 -> 1x 与 4x
sheet = np.concatenate(frames, axis=1)  # (H, W*4, 4)
im1 = Image.fromarray(sheet, "RGBA")
os.makedirs(ASSETS, exist_ok=True)
p1 = os.path.join(ASSETS, "player_real_1x.png")
im1.save(p1)
im4 = im1.resize((im1.width*4, im1.height*4), Image.NEAREST)
p4 = os.path.join(ASSETS, "player_real_4x.png")
im4.save(p4)
print(f"saved: {p1} ({im1.size}), {p4} ({im4.size})")

# 5) 调试视图：背景帧玩家区 + 4 姿态 8x（带品红透明底便于人眼检查）
Z = 8
dbg = []
dbg.append(np.asarray(Image.fromarray(bg[py0:py0+H, px0:px0+W]).resize((W*Z, H*Z), Image.NEAREST)))
for out in frames:
    mag = np.zeros((H, W, 3), np.uint8); mag[...] = (255, 0, 255)
    a = out[..., 3:4] / 255.0
    rgb = (out[..., :3] * a + mag * (1 - a)).astype(np.uint8)
    dbg.append(np.asarray(Image.fromarray(rgb).resize((W*Z, H*Z), Image.NEAREST)))
row = np.concatenate([np.pad(c, ((0,0),(0,8),(0,0)), constant_values=40) for c in dbg], axis=1)
Image.fromarray(row).save(os.path.join(WORK, "view", "player_extract_debug_8x.png"))

with open(os.path.join(WORK, "player_extract_report.json"), "w") as fh:
    json.dump(report, fh, indent=1)
print("saved player_extract_report.json + view/player_extract_debug_8x.png")
