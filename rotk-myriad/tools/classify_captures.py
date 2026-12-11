# -*- coding: utf-8 -*-
# 逐捕获点分类：地图帧 vs 菜单帧（NT 结构 + CHR 源匹配 + 地形占比）。
import os, glob
ROOT = "D:/WorkSpace/hermitix-game/rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "overworld_dump")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
src_terrain = prg[0x20080:0x20080 + 0x1800]
def score(path):
    nt = open(path, "rb").read()
    chr_rt = open(path.replace("nt_", "chr_"), "rb").read()
    sc = open(path.replace("nt_", "scroll_").replace(".bin", ".txt")).read()
    vis = nt[0:960]
    terr = sum(1 for b in vis if b == 0x0A)
    m_terr = sum(1 for i in range(0x1800, 0x2000) if chr_rt[i] == src_terrain[i - 0x1800])
    return len(set(vis)), terr, m_terr, sc.strip()
print("%-22s %6s %6s %8s  %s" % ("capture", "distinct", "terr%", "CHR20080", "scroll"))
for p in sorted(glob.glob(os.path.join(DUMP, "nt_*.bin"))):
    name = os.path.basename(p)[3:-4]
    d, t, m, sc = score(p)
    print("%-22s %6d %5.1f%% %6d/2048  %s" % (name, d, t * 100.0 / 960, m, sc))