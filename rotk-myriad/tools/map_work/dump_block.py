
# -*- coding: utf-8 -*-
import os
import numpy as np
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
GRID = 0x32 * 0x2000 + 0x1000

for col in (88, 89, 90):
    print("=== column %d entries (F: bi tb) ===" % col)
    for F in range(32):
        off = GRID + col*64 + F*2
        print("  F=%2d  bi=%3d tb=%2d" % (F, prg[off], prg[off+1]))

# Xuzhou cell block dump: col 89, row 10
off = GRID + 89*64 + 10*2
bi, tb = prg[off], prg[off+1]
print("Xuzhou cell (89,10): bi=%d tb=%d blockbase=0x%X" % (bi, tb, tb*0x2000 + bi*72))
base = tb*0x2000 + bi*72
blk = prg[base:base+72]
print("block 72 bytes:")
for r in range(9):
    print("  ", " ".join("%02X" % b for b in blk[r*8:(r+1)*8]))
print("tile idx as row-major [ty*8+tx]:")
for ty in range(8):
    print("  ", " ".join("%3d" % blk[ty*8+tx] for tx in range(8)))
print("tile idx as col-major [tx*8+ty]:")
for ty in range(8):
    print("  ", " ".join("%3d" % blk[tx*8+ty] for tx in range(8)))
print("attr bytes (8):", " ".join("%02X" % b for b in blk[64:72]))
# also neighbor cell (90,10) for continuity
off2 = GRID + 90*64 + 10*2
bi2, tb2 = prg[off2], prg[off2+1]
base2 = tb2*0x2000 + bi2*72
blk2 = prg[base2:base2+72]
print("cell (90,10): bi=%d tb=%d tile idx row-major:" % (bi2, tb2))
for ty in range(8):
    print("  ", " ".join("%3d" % blk2[ty*8+tx] for tx in range(8)))
