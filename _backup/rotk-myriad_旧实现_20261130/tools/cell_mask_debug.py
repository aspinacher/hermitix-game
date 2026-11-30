# -*- coding: utf-8 -*-
# cell_mask_debug.py — 打印对话帧目标 cell 的二值掩码（目检对位）
import sys
from PIL import Image

img = Image.open(sys.argv[1]).convert("RGB")
W, H = img.size
sx, sy = W // 256, H // 240
px = img.load()

def cell_art(cx, cy):
    pix = []
    for yy in range(8):
        row = []
        for xx in range(8):
            r, g, b = px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]
            row.append((r + g + b) // 3)
        pix.append(row)
    base = min(min(r) for r in pix)
    return [ ''.join('#' if v > base + 40 else '.' for v in row) for row in pix ]

x0, y0, x1, y1 = 2, 21, 28, 29
rows = []
for cy in range(y0, y1):
    line = []
    for cx in range(x0, x1):
        line.append(cell_art(cx, cy))
    for yy in range(8):
        rows.append(' '.join(a[yy] for a in line))
print('dialog region cells x=2..27 y=21..28 (each cell 8px):')
print(chr(10).join(rows))
