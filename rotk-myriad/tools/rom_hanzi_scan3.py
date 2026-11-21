# -*- coding: utf-8 -*-
# rom_hanzi_scan3.py — 三格式并测：1bpp 字节对齐 / 16x16 2bpp 四象限布局 / (2bpp 16B 已排除)
# 用法: python tools/rom_hanzi_scan3.py <frame.png> <rom.nes>
import sys
from PIL import Image

img = Image.open(sys.argv[1]).convert("RGB")
rom = open(sys.argv[2], "rb").read()
W, H = img.size
sx, sy = W // 256, H // 240
px = img.load()

bx, by = 20*8*sx + 4*sx, 21*8*sy + 4*sy
bg = sum(px[bx, by]) // 3

def cellmask(cx, cy):
    v = 0
    for yy in range(8):
        for xx in range(8):
            val = sum(px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]) // 3
            v = (v << 1) | (1 if val > bg + 40 else 0)
    return v

def density(cx, cy):
    d = 0
    for yy in range(8):
        for xx in range(8):
            v = sum(px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]) // 3
            if v > bg + 40: d += 1
    return d

dense = []
for cy in range(21, 28):
    for cx in range(3, 21):
        if density(cx, cy) >= 4: dense.append((cx, cy))
ds = set(dense)
blocks = []
used = set()
for (cx, cy) in dense:
    if (cx, cy) in used: continue
    if (cx+1, cy) in ds and (cx, cy+1) in ds and (cx+1, cy+1) in ds:
        cells = [(cx, cy), (cx+1, cy), (cx, cy+1), (cx+1, cy+1)]
        if any(c in used for c in cells): continue
        blocks.append((cx, cy))
        for c in cells: used.add(c)
        if len(blocks) >= 6: break

print("汉字块:", blocks)
masks = []
for (cx, cy) in blocks:
    masks.append(((cx, cy), "TL", cellmask(cx, cy)))
    masks.append(((cx+1, cy), "TR", cellmask(cx+1, cy)))
    masks.append(((cx, cy+1), "BL", cellmask(cx, cy+1)))
    masks.append(((cx+1, cy+1), "BR", cellmask(cx+1, cy+1)))

# --- pass 1: 1bpp 字节对齐（8B 窗，精确匹配，双极性）---
hits1 = []
n = len(rom) - 8
for ti in range(n):
    off = 16 + ti
    if off + 8 > len(rom): break
    w = int.from_bytes(rom[off:off+8], "big")
    if w == 0 or w == 0xFFFFFFFFFFFFFFFF: continue
    for (cell, qp, qv) in masks:
        if w == qv or w == (~qv & 0xFFFFFFFFFFFFFFFF):
            hits1.append((cell, qp, off))
print("1bpp 精确命中:", len(hits1))
for cell, qp, off in hits1[:16]:
    print("  %s%s off=0x%05x bank~%d tinbank8=%d" % (cell, qp, off, (off - 16) // 16384, ((off - 16) % 16384) // 8))

# --- pass 2: 16x16 字形（32B 对齐，四象限=4 个 8B 块，2bpp 平面）---
# 布局假设: [TLlo..TLhi] 顺序排列的 4 象限 x 平面 → 直接按 8B 块切
hits2 = []
nc = len(rom) // 32
for ci in range(nc):
    off = 16 + ci * 32
    blk = rom[off:off+32]
    if blk == bytes(32): continue
    # 4 象限 2bpp: 假设布局 = TL(lo,hi) TR(lo,hi) BL(lo,hi) BR(lo,hi)
    quads = []
    for qi in range(4):
        lo = blk[qi*8:qi*8+8]
        hi = blk[16+qi*8:16+qi*8+8] if len(blk) >= 32 else bytes(8)
        v = 0
        for y in range(8):
            l = lo[y]; h = hi[y]
            for x in range(8):
                bit = (((h >> (7 - x)) & 1) << 1) | ((l >> (7 - x)) & 1)
                v = (v << 1) | (1 if bit else 0)
        quads.append(v)
    for (cell, qp, qv) in masks:
        pass  # 象限与 mask 四分位对齐复杂，先跳过——以 1bpp 与块哈希为主
print("16x16 布局 pass 跳过（象限对齐待布局证据）")

# --- pass 3: 块指纹 —— 32B 块含字形的粗筛：统计 32B 块中与任一 mask 行模式的重合 ---
# 直接输出：每 mask 的 8 行字节模式（供人工/后续精确搜）
for (cell, qp, qv) in masks[:8]:
    rows = [(qv >> (56 - 8 * y)) & 0xFF for y in range(8)]
    print("mask %s%s 行字节:" % (cell, qp), " ".join("%02x" % r for r in rows))
