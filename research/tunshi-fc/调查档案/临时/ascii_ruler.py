#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""带列尺的 ASCII 像素图：python ascii_ruler.py 12 13"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import libA, glyph16b, CORRECT, MSB

def show(i):
    m = glyph16b(libA(i), CORRECT, MSB)
    ruler = "".join((str(c%10) if c%2==0 else " ") for c in range(16))
    print(f"--- glyph {i} (0x{i:02X}) ---")
    print("  " + ruler)
    for r,row in enumerate(m):
        print(f"{r:2d}" + "".join("#" if v else "." for v in row))

if __name__ == "__main__":
    for a in sys.argv[1:]:
        show(int(a))
