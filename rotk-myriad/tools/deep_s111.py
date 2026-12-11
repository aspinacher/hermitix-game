# -*- coding: utf-8 -*-
# s111/s147 深查：NT 行结构 + CHR 全源匹配。
import os
ROOT = "D:/WorkSpace/hermitix-game/rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "overworld_dump")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
for tag in ["s111_14050", "s147_16030"]:
    nt = open(os.path.join(DUMP, "nt_" + tag + ".bin"), "rb").read()
    print("=== " + tag + " NT 32 列(前 24 行) ===")
    for r in range(24):
        print("%2d %s" % (r, " ".join("%02X" % b for b in nt[r*32:(r+1)*32][:24])))
    vals = nt[0:960]
    hi = sum(1 for b in vals if b >= 0x80)
    print("tile>=0x80:", hi, "/960  distinct:", len(set(vals)))
    print()
# CHR 全源对比（s111）
chr_rt = open(os.path.join(DUMP, "chr_s111_14050.bin"), "rb").read()
cands = {
    "PRG 0x20080 (DFA6 地形)": 0x20080,
    "PRG 0x37200 (标题字库)": 0x37200,
    "PRG 0x1D400 (DF93 字库)": 0x1D400,
}
for name, off in cands.items():
    src = prg[off:off + 0x2000]
    if len(src) < 0x2000: continue
    m = sum(1 for i in range(0x2000) if chr_rt[i] == src[i])
    print("%-28s %5d/8192 bytes (%.1f%%)" % (name, m, m * 100.0 / 8192))