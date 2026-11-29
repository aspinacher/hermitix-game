#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""渲染任意文件偏移的 32B 字形: python render_any.py <hex_offset>..."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB

rom = open(r"D:/Desktop/吞食天地2 诸葛孔明传.nes", "rb").read()

def show(off, label=""):
    g32 = rom[off:off+32]
    m = glyph16b(g32, CORRECT, MSB)
    print(f"--- @{off:#x} {label} ---")
    for row in m:
        print("".join("#" if v else "." for v in row))

if __name__ == "__main__":
    for a in sys.argv[1:]:
        off = int(a, 16) if a.lower().startswith("0x") else int(a, 16)
        lab = sys.argv[sys.argv.index(a)+1] if False else ""
        show(off, lab)
