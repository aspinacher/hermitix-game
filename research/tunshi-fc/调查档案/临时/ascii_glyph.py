#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""ASCII 像素图输出：python ascii_glyph.py 12 13 14 15"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import libA, glyph16b, CORRECT, MSB

def show(i):
    m = glyph16b(libA(i), CORRECT, MSB)
    print(f"--- glyph {i} (0x{i:02X}) ---")
    for row in m:
        print("".join("#" if v else "." for v in row))

if __name__ == "__main__":
    for a in sys.argv[1:]:
        show(int(a))
