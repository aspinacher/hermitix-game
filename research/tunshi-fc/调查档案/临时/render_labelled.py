#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""render_labelled.py — 带「大编号」的字形判读图。

旧 render_atlas 的标签是 3x5 像素 @scale2（≈6x10px），在整图缩放显示后不可见，
导致判读时无法把字形与编号对应（此前判读错位的根因）。
本脚本：编号用 5x7 点阵 @scale5（25x35px）+ 红色框边，字形 scale 可调。
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import write_png, glyph16b, CORRECT, MSB, PRG

OUT = r"D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时"
LIB = 0x1D810

D5 = {
    '0': ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
    '1': ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    '2': ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
    '3': ["01110", "10001", "00001", "00110", "00001", "10001", "01110"],
    '4': ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    '5': ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    '6': ["00110", "01000", "10000", "11110", "10001", "10001", "01110"],
    '7': ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    '8': ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    '9': ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
    'A': ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    'B': ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    'C': ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
    'D': ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    'E': ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    'F': ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    ' ': ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
}


def draw_label(grid, W, H, x0, y0, text, scale, color):
    cx = x0
    for ch in text:
        pat = D5.get(ch, D5[' '])
        for r in range(7):
            for c in range(5):
                if pat[r][c] == '1':
                    for dy in range(scale):
                        for dx in range(scale):
                            gx, gy = cx + c * scale + dx, y0 + r * scale + dy
                            if 0 <= gx < W and 0 <= gy < H:
                                i = gx * 3
                                grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = color
        cx += 6 * scale


def render(ids, path, cols, gscale=14, lscale=5, gap=12, hexmode=False):
    n = len(ids)
    rows = (n + cols - 1) // cols
    cw = 16 * gscale
    lab_h = 9 * lscale + 8
    W = cols * cw + (cols - 1) * gap
    H = rows * (cw + lab_h) + (rows - 1) * gap
    grid = [bytearray([255]) * (W * 3) for _ in range(H)]

    def put(gx, gy, v):
        if 0 <= gx < W and 0 <= gy < H:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for idx, gid in enumerate(ids):
        r, c = divmod(idx, cols)
        ox = c * (cw + gap)
        oy = r * (cw + lab_h + gap)
        # 红框定位格
        for x in range(cw):
            put(ox + x, oy - 4, 200); put(ox + x, oy + cw + 3, 200)
        for y in range(-4, cw + 4):
            put(ox - 2, oy + y, 200); put(ox + cw + 1, oy + y, 200)
        txt = f"{gid:02X}" if hexmode else str(gid)
        draw_label(grid, W, H, ox + 3, oy - lab_h + 6, txt, lscale, 200)
        g = PRG[LIB + gid * 32: LIB + gid * 32 + 32]
        m = glyph16b(g, CORRECT, MSB)
        for y in range(16):
            for x in range(16):
                v = 0 if m[y][x] else 255
                for dy in range(gscale):
                    for dx in range(gscale):
                        put(ox + x * gscale + dx, oy + y * gscale + dy, v)
    write_png(path, W, H, grid)
    return path, W, H


if __name__ == "__main__":
    lo = int(sys.argv[1]); hi = int(sys.argv[2])
    cols = int(sys.argv[3]) if len(sys.argv) > 3 else 6
    gs = int(sys.argv[4]) if len(sys.argv) > 4 else 14
    tag = sys.argv[5] if len(sys.argv) > 5 else "LBL"
    ids = list(range(lo, hi + 1))
    for s in range(0, len(ids), cols * 2):
        chunk = ids[s:s + cols * 2]
        p, w, h = render(chunk, os.path.join(OUT, f"{tag}_{chunk[0]:03d}_{chunk[-1]:03d}.png"), cols, gs)
        print(p, w, h)