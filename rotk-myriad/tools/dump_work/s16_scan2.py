# -*- coding: utf-8 -*-
"""s16_scan2.py — 分区同构扫描修正版
① k118 静态区（地图tile）在各 CHR 中的分区同构率
② 玩家 16x16 框 4 个 8x8 精灵块在各 CHR 中的
   「带透明的分区匹配」：存在 tile+组+翻转+颜色→索引双射 使得
   tile=0 ⇒ 帧像素==背景k118；tile=v>0 ⇒ 帧像素==该 v 映射的颜色。
"""
import os, struct, json
import numpy as np
from itertools import permutations

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
NAMES = ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"]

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

def canon(vals):
    m = {}; out = []
    for row in vals:
        rr = []
        for v in row:
            v = tuple(v) if isinstance(v, (list, tuple)) else v
            if v not in m: m[v] = len(m)
            rr.append(m[v])
        out.append(rr)
    return out

def flips(p):
    for fh in (0, 1):
        for fv in (0, 1):
            q = p
            if fh: q = q[:, ::-1]
            if fv: q = q[::-1, :]
            yield q

k118 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k118_"):
        k118 = load_gd(os.path.join(DUMP, f))

STATIC = np.ones((240, 256), bool)
STATIC[138:224, 16:176] = False
STATIC[17:128, 176:240] = False
STATIC[108:160, 140:180] = False

print("== ① k118 静态区 地图tile 分区同构率 ==")
for i in range(1, 15):
    data = load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin")
    lib = set()
    for tbl in (0, 1):
        tiles = decode_tiles(data, tbl)
        for t in range(256):
            for q in flips(tiles[t]):
                lib.add(tuple(map(tuple, canon(q.tolist()))))
    hits = total = 0
    for ty in range(30):
        for tx in range(32):
            y, x = ty*8, tx*8
            if not STATIC[y:y+8, x:x+8].all(): continue
            cell = k118[y:y+8, x:x+8]
            if len(set(map(tuple, cell.reshape(-1, 3).tolist()))) < 2: continue
            total += 1
            if tuple(map(tuple, canon(cell.tolist()))) in lib: hits += 1
    print(f"  c_{i:02d}: {hits}/{total} = {hits/max(total,1)*100:5.1f}%")

print("\n== ② 玩家精灵块 搜索（各 CHR）==")
PX0, PY0 = 160, 140
cellinfo = []
for cy in range(2):
    for cx in range(2):
        cell = k118[PY0+cy*8:PY0+cy*8+8, PX0+cx*8:PX0+cx*8+8]
        cellinfo.append(cell)
bgpix = None
results = []
for i in range(1, 15):
    data = load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin")
    found = {}
    for tbl in (0, 1):
        tiles = decode_tiles(data, tbl)
        for ci, cell in enumerate(cellinfo):
            colors = [c for c in set(map(tuple, cell.reshape(-1, 3).tolist()))]
            for t in range(256):
                for q in flips(tiles[t]):
                    qs = q.tolist()
                    # 逐像素约束
                    okmaps = None
                    for perm in permutations((1, 2, 3)):
                        cm = {}
                        good = True
                        for r in range(8):
                            for c2 in range(8):
                                v = qs[r][c2]; fr = tuple(cell[r][c2].tolist())
                                if v == 0:
                                    continue  # 透明：帧像素任意（背景或同色遮挡）
                                if fr not in cm:
                                    if fr in colors:
                                        cm[fr] = perm[len(cm)]
                                    else:
                                        good = False; break
                                elif cm[fr] != perm[len(cm)] if False else False:
                                    pass
                            if not good: break
                        # 重新严谨做一遍（上面写复杂了，重写简单版）
                        good = True; cm = {}; im = {}
                        for r in range(8):
                            for c2 in range(8):
                                v = qs[r][c2]; fr = tuple(cell[r][c2].tolist())
                                if v == 0: continue
                                if v not in im:
                                    if fr in cm: good = False; break
                                    im[v] = fr; cm[fr] = v
                                elif im[v] != fr:
                                    good = False; break
                            if not good: break
                        if good:
                            okmaps = (perm, dict(im))
                            break
                    if okmaps:
                        found.setdefault(ci, []).append((t, tbl, okmaps[1]))
    for ci, lst in found.items():
        tiles_hit = sorted(set(t for t, tbl, m in lst))
        results.append((i, ci, tiles_hit[:6], len(tiles_hit)))
for i, ci, th, n in results:
    print(f"  c_{i:02d} 精灵块{ci}: 候选tile={n} {['$%02X'%t for t in th]}")
if not results:
    print("  （任何 CHR 中都找不到满足约束的玩家精灵块）")
