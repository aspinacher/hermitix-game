import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB, write_png
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
for gid, off in [(0xDC, 0x1F3A0), (0xE6, 0x1F4E0), (0xEF, 0x1F600)]:
    m = glyph16b(rom[off:off+32], CORRECT, MSB)
    s = 14
    w, h = 16*s, 16*s
    rows = []
    for y in range(h):
        rows.append(b"".join((b"\xff\xff\xff" if not m[y//s][x//s] else b"\x00\x00\x00") for x in range(w)))
    write_png(f"U8_{gid:02X}.png", w, h, rows)
    print("wrote", f"U8_{gid:02X}.png")
