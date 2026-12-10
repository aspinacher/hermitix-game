# -*- coding: utf-8 -*-
"""s14_bgvote.py — BG 图案表判定 + 槽位→RGB 校准 + 行走帧 CHR/调色板有效性
1) f_09 vs k118 逐像素差异分布（预期仅 对话框/右窗/玩家/NPC浮动）
2) f_09 用 nt_8 + c_09 两表做投票一致性 → BG 表
3) 槽位(group*4+v)→modal RGB + p_09 的 NES 索引
4) k118 静态区 8x8 块与 c_09 精确匹配率（验证 CHR/palette 在行走时刻仍有效）
"""
import os, struct, json
import numpy as np
from PIL import Image
from collections import Counter, defaultdict

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def load_bin(name): return open(os.path.join(DUMP, name), "rb").read()

def decode_tiles(chrdata, table):
    base = table * 4096
    tiles = np.zeros((256, 8, 8), np.uint8)
    for t in range(256):
        ch = chrdata[base + t*16: base + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(ch[0:8], np.uint8).reshape(8, 1), axis=1)
        hi = np.unpackbits(np.frombuffer(ch[8:16], np.uint8).reshape(8, 1), axis=1)
        tiles[t] = (lo | (hi << 1)).astype(np.uint8)
    return tiles

def bg_index_image(nt, tiles):
    img = np.zeros((240, 256), np.uint8)
    grp = np.zeros((240, 256), np.uint8)
    for ty in range(30):
        for tx in range(32):
            t = nt[ty*32 + tx]
            at = nt[960 + (ty//4)*8 + (tx//4)]
            shift = ((ty % 4)//2)*4 + ((tx % 4)//2)*2
            g = (at >> shift) & 3
            img[ty*8:ty*8+8, tx*8:tx*8+8] = tiles[t]
            grp[ty*8:ty*8+8, tx*8:tx*8+8] = g
    return img, grp

f09 = load_gd(os.path.join(DUMP, "f_09_story_1.gd"))
k118 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k118_"):
        k118 = load_gd(os.path.join(DUMP, f))
diff = np.any(f09 != k118, axis=2)
print(f"f_09 vs k118: diffpx={int(diff.sum())} ({diff.mean()*100:.1f}%)")
# 差异按 16x16 块汇总，打印差异块
blk = diff.reshape(15, 16, 16, 16).any(axis=(1, 3))
rows = []
for by in range(15):
    row = "".join("#" if blk[by, bx] else "." for bx in range(16))
    rows.append(f"  y{by*16:3d}: {row}")
print("\n".join(rows))

# BG 表投票（f_09）
nt = load_bin("nt_8.bin")
c09 = load_bin("c_09_story_1.bin")
p09 = load_bin("p_09_story_1.bin")
print("\np_09 BG NES索引:", list(p09[:16]))
print("p_09 精灵 NES索引:", list(p09[16:32]))
best = None
for tbl in (0, 1):
    tiles = decode_tiles(c09, tbl)
    idx, grp = bg_index_image(nt, tiles)
    slot = grp*4 + idx
    votes = defaultdict(Counter)
    for s, c in zip(slot.ravel().tolist(), map(tuple, f09.reshape(-1, 3).tolist())):
        votes[s][c] += 1
    agree = sum(c.most_common(1)[0][1] for c in votes.values())
    cons = agree / slot.size
    print(f"table{tbl}: 一致率={cons*100:.2f}%")
    if best is None or cons > best[1]:
        best = (tbl, cons, votes, tiles, idx, grp)
tbl, cons, votes, tiles, idx, grp = best
print(f"--> BG 图案表 = table{tbl}")
slot_rgb = {s: c.most_common(1)[0][0] for s, c in votes.items()}
slot_n = {s: c.most_common(1)[0][1] for s, c in votes.items()}
print("槽位→RGB (NES索引 = p09[slot]):")
for s in sorted(slot_rgb):
    print(f"  slot{s:2d} nes={p09[s]:3d} rgb={slot_rgb[s]} n={slot_n[s]}")

# k118 静态区匹配率（排除: 底部对话框区 x16-175,y138-224 / 右窗 x176-239,y17-127 / 玩家+NPC x140-180,y108-160）
mask = np.ones((240, 256), bool)
mask[138:224, 16:176] = False
mask[17:128, 176:240] = False
mask[108:160, 140:180] = False
tiles_w = decode_tiles(c09, tbl)
ok = 0; bad = 0
badcells = []
for ty in range(30):
    for tx in range(32):
        y, x = ty*8, tx*8
        if not mask[y:y+8, x:x+8].all(): continue
        t = nt[ty*32 + tx]
        at = nt[960 + (ty//4)*8 + (tx//4)]
        shift = ((ty % 4)//2)*4 + ((tx % 4)//2)*2
        g = (at >> shift) & 3
        pred = np.array([[slot_rgb.get(g*4+int(v), (-1,-1,-1)) for v in row] for row in tiles_w[t]])
        act = k118[y:y+8, x:x+8]
        if np.array_equal(pred, act): ok += 1
        else:
            bad += 1
            if len(badcells) < 8: badcells.append((tx, ty, t, g))
print(f"\nk118 静态区 8x8 块精确匹配: ok={ok} bad={bad} rate={ok/(ok+bad)*100:.2f}%")
print("样例不匹配块(tx,ty,tile,grp):", badcells)

# 槽位表落盘
out = {str(s): {"nes_index": int(p09[s]), "rgb": list(slot_rgb[s]), "votes": int(slot_n[s])} for s in slot_rgb}
with open(os.path.join(WORK, "slot_rgb_story1.json"), "w") as fh:
    json.dump({"bg_table": tbl, "consistency": cons, "slots": out}, fh, indent=1)
print("saved slot_rgb_story1.json")
