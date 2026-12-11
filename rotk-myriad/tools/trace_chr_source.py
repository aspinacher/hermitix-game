# -*- coding: utf-8 -*-
# south_end/east_end 结构 + CHR 全 PRG 溯源。
import os
ROOT = "D:/WorkSpace/hermitix-game/rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "overworld_dump")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
for tag in ["south_end", "east_end"]:
    nt = open(os.path.join(DUMP, "nt_" + tag + ".bin"), "rb").read()
    print("=== " + tag + " ===")
    for r in range(0, 28, 2):
        print("%2d %s" % (r, " ".join("%02X" % b for b in nt[r*32:(r+1)*32][:20])))
    vals = nt[0:960]
    print("distinct:", len(set(vals)), " 0A%:", round(sum(1 for b in vals if b == 0x0A) * 100.0 / 960, 1))
    print()
# CHR 溯源：east_end 的 CHR-RAM 8KB 在 PRG 中的位置
chr_rt = open(os.path.join(DUMP, "chr_east_end.bin"), "rb").read()
best = []
for off in range(0, len(prg) - 0x2000, 16):
    m = sum(1 for i in range(0, 0x1000) if prg[off + i] == chr_rt[i])
    if m > 0x800:
        best.append((m, off))
best.sort(reverse=True
)
print("PRG 中与 east_end CHR[0:0x1000] 匹配>2048 字节的偏移:")
for m, off in best[:6]:
    print("  PRG 0x%05X: %d/4096 (%.1f%%)" % (off, m, m * 100.0 / 4096))