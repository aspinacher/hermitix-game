import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
FB = 0x1D820
def show(gid, label):
    m = glyph16b(rom[FB+gid*32:FB+gid*32+32], CORRECT, MSB)
    print(f"--- {label} ({gid:02X}) ---")
    for row in m:
        print("".join("#" if v else "." for v in row))
show(0xDC, "UNKNOWN")
for gid, lab in [(0x11,"婁"),(0x83,"青"),(0xC7,"蓮"),(0xB5,"衝"),(0x86,"輔"),(0xED,"庫"),(0xC0,"素")]:
    show(gid, lab)
show(0x99, "賈")
show(0xD7, "廳")
