# -*- coding: utf-8 -*-
# rom_hanzi_scan2.py — 对话帧自动检测汉字块(2x2 满内容 cell)，全 ROM 2bpp 字模扫描匹配
# 用法: python tools/rom_hanzi_scan2.py <frame.png> <rom.nes>
import sys
from PIL import Image

img = Image.open(sys.argv[1]).convert("RGB")
rom = open(sys.argv[2], "rb").read()
W, H = img.size
sx, sy = W // 256, H // 240
px = img.load()

bx, by = 20*8*sx + 4*sx, 21*8*sy + 4*sy
bg = sum(px[bx, by]) // 3

def density(cx, cy):
    d = 0
    for yy in range(8):
        for xx in range(8):
            v = sum(px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]) // 3
            if v > bg + 40: d += 1
    return d

def cellmask(cx, cy):
    v = 0
    for yy in range(8):
        for xx in range(8):
            val = sum(px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]) // 3
            v = (v << 1) | (1 if val > bg + 40 else 0)
    return v

dense = []
for cy in range(21, 28):
    for cx in range(3, 21):
        d = density(cx, cy)
        if d >= 4: dense.append((cx, cy))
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
        if len(blocks) >= 8: break

print("检测到汉字块(左上坐标):", blocks)
quads = []
for (cx, cy) in blocks:
    quads.append(((cx, cy), "TL", cellmask(cx, cy)))
    quads.append(((cx+1, cy), "TR", cellmask(cx+1, cy)))
    quads.append(((cx, cy+1), "BL", cellmask(cx, cy+1)))
    quads.append(((cx+1, cy+1), "BR", cellmask(cx+1, cy+1)))

hits = []
tile_count = (len(rom) - 16) // 16
for ti in range(tile_count):
    off = 16 + ti * 16
    t = rom[off:off+16]
    lo, hi = t[0:8], t[8:16]
    v = 0
    for y in range(8):
        l = lo[y]; h = hi[y]
        for x in range(8):
            bit = (((h >> (7 - x)) & 1) << 1) | ((l >> (7 - x)) & 1)
            v = (v << 1) | (1 if bit else 0)
    if v == 0: continue
    for (cell, qp, qv) in quads:
        d = bin(v ^ qv).count("1")
        if d <= 4:
            hits.append((d, cell[0], cell[1], qp, ti, off))
hits.sort()
print("2bpp 匹配命中:", len(hits), "条（距离<=4，前 24）")
for d, qx, qy, qp, ti, off in hits[:24]:
    print("  dist=%d cell=(%d,%d)%s tile#%d off=0x%05x bank~%d tinbank=%d" % (d, qx, qy, qp, ti, off, (off - 16) // 16384, ((off - 16) % 16384) // 16))
if not hits:
    print("  2bpp 无命中——需试 1bpp/16x16 布局变体")
