
# -*- coding: utf-8 -*-
import os
import numpy as np
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
GRID_BASE = 0x32 * 0x2000 + 0x1000
g = np.frombuffer(prg[GRID_BASE:GRID_BASE + 8192], dtype=np.uint8).reshape(128, 32, 2)
bi = g[..., 0]; tb = g[..., 1]
print("bi hist:", np.bincount(bi.ravel(), minlength=256).tolist())
print("tb distinct:", sorted(set(tb.ravel().tolist())))
tbc = np.bincount(tb.ravel(), minlength=64)
print("tb hist:", tbc.tolist())
print("unique (bi,tb) pairs:", len(set(zip(bi.ravel().tolist(), tb.ravel().tolist()))), "of 4096")
# hexdump of decode code region 0xD8F0-0xDA70
for base in range(0xD8F0, 0xDA70, 16):
    row = prg[base:base+16]
    print("0x%04X: %s" % (base, " ".join("%02X" % b for b in row)))
