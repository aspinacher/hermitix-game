#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""单字/多字放大：python zoom.py 4 7  (可多个字形号)"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import render_atlas, OUTDIR

if __name__ == "__main__":
    codes = [int(a) for a in sys.argv[1:]]
    path = os.path.join(OUTDIR, "ZOOM_" + "_".join(str(c) for c in codes) + ".png")
    render_atlas(codes, path, cols=4, scale=28, gap=10, lab_h=20)
    print(path)
