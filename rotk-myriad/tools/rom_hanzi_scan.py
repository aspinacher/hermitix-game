# -*- coding: utf-8 -*-
# rom_hanzi_scan.py — 从对话帧提取汉字 cell 掩码，全 ROM 2bpp 字模扫描匹配（bank25 重估）
# 用法: python tools/rom_hanzi_scan.py <frame.png> <rom.nes>
import sys
from PIL import Image

NL = chr(10)

# 对话帧（f0300）中的目标 cell（32x30 网格坐标）：皇/帝 各 4 cell
TARGETS = [
    ("huangTL", 3, 22), ("huangTR", 4, 22), ("huangBL", 3, 23), ("huangBR", 4, 23),
    ("diTL",    5, 22), ("diTR",    6, 22), ("diBL",    5, 23), ("diBR",    6, 23),
]

img = Image.open(sys.argv[1]).convert("RGB")
W, H = img.size
sx, sy = W // 256, H // 240
px = img.load()

def cell_mask(cx, cy):
    # 对话框内底色采样：取 cell 四角外扩像素的中位亮度近似——直接用最暗众数
    pix = []
    for yy in range(8):
        for xx in range(8):
            r, g, b = px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]
            pix.append((r + g + b) // 3)
    base = max(set(pix), key=pix.count) if False else min(pix)  # 对话框内文字亮、底暗→底=最暗
    return tuple(1 if v > base + 40 else 0 for v in pix)

targets = {}
for name, cx, cy in TARGETS:
    m = cell_mask(cx, cy)
    v = 0
    for bit in m: v = (v << 1) | bit
    targets[name] = v

rom = open(sys.argv[2], "rb").read()
print("ROM 大小: %d 字节 (%d 个 16KB bank)" % (len(rom), (len(rom) - 16) // 16384))

results = []
tile_count = (len(rom) - 16) // 16
for ti in range(tile_count):
    off = 16 + ti * 16
    t = rom[off:off+16]
    lo = t[0:8]; hi = t[8:16]
    v = 0
    ok = True
    for y in range(8):
        l = lo[y]; h = hi[y]
        for x in range(8):
            bit = ((h >> (7 - x)) & 1) << 1 | ((l >> (7 - x)) & 1)
            v = (v << 1) | (1 if bit else 0)
    if v == 0:
        continue
    for name, tv in targets.items():
        diff = bin(v ^ tv).count("1")
        if diff <= 6:
            results.append((diff, name, ti, off, v))

results.sort()
print("匹配结果（汉明距离<=6，按距离排序，前 24 条）:")
for diff, name, ti, off, v in results[:24]:
    print("  dist=%d %s tile#%d off=0x%05x bank~%d tile_in_bank=%d" % (diff, name, ti, off, (off - 16) // 16384, ((off - 16) % 16384) // 16))
if not results:
    print("  无匹配——考虑对齐/格式变体（线性位图/1bpp）")
