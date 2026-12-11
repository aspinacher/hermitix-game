
# -*- coding: utf-8 -*-
import os
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
print("prg.bin size:", len(prg))

DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x20, 0x22, 0x24]   # 4 distinct banks (DA60 was 4 values x4)
GRID_BASE = 0x32 * 0x2000 + 0x1000

# group g in 0..3 -> table base (non-alt) and alt table base
def table_base(g, alt):
    return DA60[g % 4] * 0x2000 + (DA50[g % 4] - 0x80) * 0x100 + (0 if alt else 0x300)

# sanity: tables readable?
for g in range(4):
    for alt in (0, 1):
        b = table_base(g, alt)
        print("g=%d alt=%d base=0x%05X first rec=%s" % (g, alt, b, prg[b:b+4].hex()))

# per-cell group inference
gmap = np.zeros((128, 32), dtype=np.int8)     # [D][F]
conf = np.zeros((128, 32), dtype=np.float32)
for D in range(128):
    for F in range(32):
        off = GRID_BASE + D * 64 + F * 2
        bi, tb = prg[off], prg[off + 1]
        blk = prg[tb * 0x2000 + bi * 64: tb * 0x2000 + bi * 64 + 128]
        best = (-1.0, 0)
        for g in range(4):
            cnt = {}
            for ty in range(8):
                for tx in range(8):
                    ti = blk[ty * 8 + tx]
                    alt = 1 if blk[64 + ty * 8 + tx] else 0
                    b = table_base(g, alt) + ti * 4
                    rec = bytes(prg[b:b+4])
                    cnt[rec] = cnt.get(rec, 0) + 1
            u = max(cnt.values()) / 64.0
            if u > best[0]:
                best = (u, g)
        gmap[D, F] = best[1]
        conf[D, F] = best[0]

print("g* histogram:", np.bincount(gmap.ravel(), minlength=4).tolist())
print("mean uniformity: %.3f" % conf.mean())
print("column mode of g* (128):")
cm = [int(np.bincount(gmap[D], minlength=4).argmax()) for D in range(128)]
print("".join(str(x) for x in cm))
print("row mode of g* (32):")
rm = [int(np.bincount(gmap[:, F], minlength=4).argmax()) for F in range(32)]
print("".join(str(x) for x in rm))
print("g-map as 128x32 text (rows=F 0..31, cols=D 0..127):")
for F in range(32):
    print("".join(str(int(gmap[D, F])) for D in range(128)))
np.save(os.path.join(ROOT, "tools", "map_work", "gmap.npy"), gmap)
np.save(os.path.join(ROOT, "tools", "map_work", "gconf.npy"), conf)
print("saved gmap.npy / gconf.npy")
