#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""ascii_glyphs.py — 把 libA 字形按定案位序转成 ASCII art（每像素 1 字符），供精确判读。

定案参数（来自 png_glyph.py）：
  CORRECT = (0,2,1,3)  tile0=TL(+0x00) tile1=BL(+0x08) tile2=TR(+0x10) tile3=BR(+0x24)
  MSB = False          LSB-first
字形 = 32B，1bpp，16x16。
"""
import sys

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
rom = open(ROM, "rb").read()
PRG = rom[16:16 + 640 * 1024]
LIB = 0x1D810


def glyph16(gid):
    g32 = PRG[LIB + gid * 32: LIB + gid * 32 + 32]
    tiles = []
    for t in range(4):
        b8 = g32[t * 8:t * 8 + 8]
        rows = [[(b8[y] >> x) & 1 for x in range(8)] for y in range(8)]  # LSB-first
        tiles.append(rows)
    m = [[0] * 16 for _ in range(16)]
    pos = {0: (0, 0), 2: (0, 8), 1: (8, 0), 3: (8, 8)}   # CORRECT=(0,2,1,3)
    for k, t in enumerate(tiles):
        oy, ox = pos[k]
        for y in range(8):
            for x in range(8):
                m[oy + y][ox + x] = t[y][x]
    return m


def dump(gids):
    out = []
    for gid in gids:
        m = glyph16(gid)
        out.append(f"--- gid {gid} (0x{gid:02X}) ---")
        for row in m:
            out.append("".join("#" if v else "." for v in row))
    return "\n".join(out)


if __name__ == "__main__":
    lo, hi = int(sys.argv[1]), int(sys.argv[2])
    per = int(sys.argv[3]) if len(sys.argv) > 3 else 12
    s = lo
    while s <= hi:
        e = min(hi, s + per - 1)
        print(dump(list(range(s, e + 1))))
        s = e + 1