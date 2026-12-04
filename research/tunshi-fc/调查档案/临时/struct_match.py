import os
import csv, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
FB = 0x1D820  # file base of main font

known = {}   # id -> (hanzi, bitmap)
with open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv", encoding="utf-8") as f:
    for r in csv.DictReader(f):
        gid = int(r["glyph_id_hex"], 16)
        h = r["hanzi_myread"] or r["hanzi_worker"] or r["hanzi_old_fontmap"]
        if h and r["confidence"] in ("H","M","L"):
            bm = glyph16b(rom[FB+gid*32:FB+gid*32+32], CORRECT, MSB)
            known[gid] = (h, bm)

def region(bm, x0, x1, y0, y1):
    return [row[x0:x1] for row in bm[y0:y1]]

def sim(a, b):
    # a,b: 2D bool arrays same shape; 返回 IoU
    inter = sum(1 for ra, rb in zip(a,b) for x,y in zip(ra,rb) if x and y)
    union = sum(1 for ra, rb in zip(a,b) for x,y in zip(ra,rb) if x or y)
    return inter/union if union else 0.0

REGIONS = {"左半": (0,8,0,16), "右半": (8,16,0,16), "上四": (0,16,0,4), "中四": (0,16,4,8), "下八": (0,16,8,16), "右下": (8,16,8,16), "左下": (0,8,8,16), "右上": (8,16,0,8)}
for gid in (0xDC, 0xE6, 0xEF):
    bm = glyph16b(rom[FB+gid*32:FB+gid*32+32], CORRECT, MSB)
    print(f"===== glyph {gid:02X} =====")
    for rname,(x0,x1,y0,y1) in REGIONS.items():
        r = region(bm, x0,x1,y0,y1)
        scores = []
        for kg,(kh,kb) in known.items():
            scores.append((sim(r, region(kb,x0,x1,y0,y1)), kh, kg))
        scores.sort(reverse=True)
        top = " ".join(f"{s:.2f}:{h}({k:02X})" for s,h,k in scores[:4])
        print(f"  {rname}: {top}")
