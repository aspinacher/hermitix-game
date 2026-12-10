# -*- coding: utf-8 -*-
"""s16_scan.py — ① a_chg 序列里找宫殿场景 ② 14 份 CHR 分区同构扫描（地图tile是否可 recovering）
分区同构：8x8 块颜色划分 与 tile 值划分(0..3) 存在双射（含翻转），且颜色数>=2。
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

def load_bin(name): return open(os.path.join(DUMP, name), "rb").read()

k118 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k118_"):
        k118 = load_gd(os.path.join(DUMP, f))

STATIC = np.ones((240, 256), bool)
STATIC[138:224, 16:176] = False
STATIC[17:128, 176:240] = False
STATIC[108:160, 140:180] = False

print("== ① a_chg 54 帧扫描（与 k118 静态区一致率）==")
chg = sorted([f for f in os.listdir(DUMP) if f.startswith("a_chg") and f.endswith(".gd")],
             key=lambda s: int(s.split("chg")[1].split("_")[0]))
best = []
for f in chg:
    fr = load_gd(os.path.join(DUMP, f))
    nb = float(np.any(fr != 0, axis=2).mean())
    same = float(np.all(fr == k118, axis=2)[STATIC].mean())
    best.append((same, nb, f, len(set(map(tuple, fr.reshape(-1, 3).tolist())))))
for same, nb, f, nc in sorted(best, reverse=True)[:8]:
    print(f"  {f}: 静态区一致={same*100:6.2f}% 非黑={nb*100:5.1f}% 色数={nc}")

print("\n== ② CHR 分区同构扫描（k118 静态区）==")
def decode_tiles(chrdata, table):
    base = table * 4096
    tiles = np.zeros((256, 8, 8), np.uint8)
    for t in range(256):
        ch = chrdata[base + t*16: base + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(ch[0:8], np.uint8).reshape(8, 1), axis=1)
        hi = np.unpackbits(np.frombuffer(ch[8:16], np.uint8).reshape(8, 1), axis=1)
        tiles[t] = (lo | (hi << 1)).astype(np.uint8)
    return tiles

def part_signature(cells_vals):
    # 把 0..3 的值划分映射为规范化签名（连通值分组）
    return None

def canon_pattern(pat):
    # pat: 8x8 值数组 → 规范化：按值首次出现顺序重编号 0,1,2...
    m = {}; out = []
    for row in pat:
        rr = []
        for v in row:
            if v not in m: m[v] = len(m)
            rr.append(m[v])
        out.append(rr)
    return out

def cell_colors_partition(cell):
    return canon_pattern(cell.tolist())

# 预计算每份 CHR 全部 tile 的规范化模式（4 个翻转）
chr_files = [f"c_{i:02d}_{NAMES[i-1]}.bin" for i in range(1, 15)]
results = []
for cf in chr_files:
    data = load_bin(cf)
    hits = 0; total = 0
    # tile 模式库: 规范化签名 -> list
    for tbl in (0, 1):
        tiles = decode_tiles(data, tbl)
        lib = {}
        for t in range(256):
            for fh in (0, 1):
                for fv in (0, 1):
                    p = tiles[t]
                    if fh: p = p[:, ::-1]
                    if fv: p = p[::-1, :]
                    sig = tuple(map(tuple, canon_pattern(p.tolist())))
                    lib.setdefault(sig, []).append((t, tbl, fh, fv))
        # k118 静态块
        for ty in range(30):
            for tx in range(32):
                y, x = ty*8, tx*8
                if not STATIC[y:y+8, x:x+8].all(): continue
                cell = k118[y:y+8, x:x+8]
                nc = len(set(map(tuple, cell.reshape(-1, 3).tolist())))
                if nc < 2: continue
                total += 1
                sig = tuple(map(tuple, canon_pattern(cell.tolist())))
                if sig in lib: hits += 1
        results.append((hits / max(total, 1), cf, tbl, hits, total))
for rate, cf, tbl, hits, total in sorted(results, reverse=True)[:6]:
    print(f"  {cf} t{tbl}: 分区同构率={rate*100:5.1f}% ({hits}/{total})")
