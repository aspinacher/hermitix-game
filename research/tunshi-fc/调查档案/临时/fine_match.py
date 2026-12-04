import csv, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
FB = 0x1D820
known = {}
with open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv", encoding="utf-8") as f:
    for r in csv.DictReader(f):
        gid = int(r["glyph_id_hex"], 16)
        h = r["hanzi_myread"] or r["hanzi_worker"] or r["hanzi_old_fontmap"]
        if h and r["confidence"] in ("H","M","L"):
            known[gid] = (h, glyph16b(rom[FB+gid*32:FB+gid*32+32], CORRECT, MSB))

# 4x4 网格，每块 4x4
def blocks(bm):
    out = {}
    for by in range(4):
        for bx in range(4):
            out[(bx,by)] = [[bm[y][x] for x in range(bx*4, bx*4+4)] for y in range(by*4, by*4+4)]
    return out
def sim(a, b):
    inter = sum(1 for ra, rb in zip(a, b) for x, y in zip(ra, rb) if x and y)
    union = sum(1 for ra, rb in zip(a, b) for x, y in zip(ra, rb) if x or y)
    return inter/union if union else 0.0

import sys as _s
for gid in [int(x,16) for x in _s.argv[1:]]:
    bm = glyph16b(rom[FB+gid*32:FB+gid*32+32], CORRECT, MSB)
    B = blocks(bm)
    print(f"===== {gid:02X} =====")
    for by in range(4):
        for bx in range(4):
            blk = B[(bx,by)]
            if not any(any(r) for r in blk): continue
            scores = sorted(((sim(blk, blocks(kb)[(bx,by)]), h, kg) for kg,(h,kb) in known.items()), reverse=True)
            top = " ".join(f"{s:.2f}:{h}" for s,h,_ in scores[:3])
            print(f"  块({bx},{by}): {top}")
