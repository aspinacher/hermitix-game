# -*- coding: utf-8 -*-
# v7 分析：NT 滚动性（连续帧差异）+ CHR 源 + 地形结构。
import os, glob
ROOT = "D:/WorkSpace/hermitix-game/rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "overworld_dump")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
src_terrain = prg[0x20080:0x20080 + 0x1800]
files = sorted(glob.glob(os.path.join(DUMP, "nt_*.bin")), key=lambda p: os.path.getmtime(p))
print("%-20s %6s %6s %7s %8s" % ("capture", "distinct", "terr%", "CHR terr", "diffPrev"))
prev = None
for p in files:
    nt = open(p, "rb").read()
    chr_rt = open(p.replace("nt_", "chr_"), "rb").read()
    vis = nt[0:960]
    terr = sum(1 for b in vis if b == 0x0A)
    m = sum(1 for i in range(0x1800, 0x2000) if chr_rt[i] == src_terrain[i - 0x1800])
    d = sum(1 for a, b in zip(vis, prev)) if prev else 0
    print("%-20s %6d %5.1f%% %5d/2048 %7d" % (os.path.basename(p)[3:-4], len(set(vis)), terr * 100.0 / 960, m, d))
    prev = vis