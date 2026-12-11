# -*- coding: utf-8 -*-
# NT 真值分析：屏幕 32x28 tile 值分布 + CHR 源比对（0x20080 地形源 vs 0x37200 标题字库）。
import os, json
ROOT = "D:/WorkSpace/hermitix-game/rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "overworld_dump")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()

# 1) NT 屏幕区解板：nt[0:960] = 32x30 tile（可见 32x28 + 底部两行）
nt = open(os.path.join(DUMP, "nt_walk_01.bin"), "rb").read()
rows = []
for r in range(30):
    row = nt[r*32:(r+1)*32]
    rows.append(" ".join("%02X" % b for b in row[:16]))
print("=== nt_walk_01 前 16 列 ====")
for i, r in enumerate(rows):
    print("%2d %s" % (i, r))

# 2) 统计值域
vals = set(nt[0:960])
print("NT values range:", hex(min(vals)), "-", hex(max(vals)), "distinct:", len(vals))

# 3) CHR 源比对
chr_rt = open(os.path.join(DUMP, "chr_walk_01.bin"), "rb").read()
src_20080 = prg[0x20080:0x20080 + 0x1800]
src_37200 = prg[0x37200:0x37200 + 0x1800]
def match(a, b):
    return sum(1 for i in range(min(len(a), len(b))) if a[i] == b[i])
print("CHR vs PRG 0x20080 (DFA6 地形源, $1800-$1FFF):", match(chr_rt[0x1800:0x2000], src_20080), "/ 2048 bytes")
print("CHR vs PRG 0x37200 (标题字库):", match(chr_rt, src_37200), "/ 2048 bytes")

# 4) 调色板
pal = open(os.path.join(DUMP, "pal_walk_01.bin"), "rb").read()
print("palette:", " ".join("%02X" % b for b in pal))

# 5) scroll
sc = open(os.path.join(DUMP, "scroll_walk_01.txt")).read()
print("scroll:", sc)