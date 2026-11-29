#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""渲染大尺度判读图鉴：每张 12 字（2行x6列），scale=14，顶部十进制编号。"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import render_atlas, PRG, OUTDIR

os.makedirs(OUTDIR, exist_ok=True)

def render_range(lo, hi):
    n = hi - lo + 1
    per = 12
    s = lo
    while s <= hi:
        e = min(hi, s + per - 1)
        codes = list(range(s, e + 1))
        path = os.path.join(OUTDIR, f"READ_{s:03d}_{e:03d}.png")
        render_atlas(codes, path, cols=6, scale=14, gap=8, lab_h=18)
        s = e + 1

render_range(0, 71)
render_range(144, 255)
print("done")
