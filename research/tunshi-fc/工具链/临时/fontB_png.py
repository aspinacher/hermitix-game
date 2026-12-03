# -*- coding: utf-8 -*-
"""渲染字库B全部160个字形为PNG，供人工/视觉判读"""
from PIL import Image, ImageDraw, ImageFont
import os

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
data = open(ROM, 'rb').read()
FB = 0x84210
OUT = _os.path.dirname(_os.path.abspath(__file__))  # 本脚本所在 临时/ 目录（自定位）

SC = 4           # 像素放大倍数
GW, GH = 16, 16  # 字形尺寸
CELL_W = GW * SC + 8
CELL_H = GH * SC + 22     # 预留标签行

def render_glyph(rec):
    """rec=32B, 象限序 TL,BL,TR,BR -> 16x16 (TL|TR / BL|BR)"""
    q = [rec[0:8], rec[8:16], rec[16:24], rec[24:32]]
    px = []
    for r in range(8):
        row = []
        for c in range(8):
            row.append(1 if (q[0][r] >> (7 - c)) & 1 else 0)
        for c in range(8):
            row.append(1 if (q[2][r] >> (7 - c)) & 1 else 0)
        px.append(row)
    for r in range(8):
        row = []
        for c in range(8):
            row.append(1 if (q[1][r] >> (7 - c)) & 1 else 0)
        for c in range(8):
            row.append(1 if (q[3][r] >> (7 - c)) & 1 else 0)
        px.append(row)
    return px

def make_sheet(ids, path, cols=8, title=''):
    rows = (len(ids) + cols - 1) // cols
    W = cols * CELL_W + 4
    H = rows * CELL_H + 30
    img = Image.new('RGB', (W, H), (30, 30, 34))
    d = ImageDraw.Draw(img)
    try:
        font = ImageFont.truetype('arial.ttf', 13)
        fontb = ImageFont.truetype('arialbd.ttf', 15)
    except Exception:
        font = ImageFont.load_default(); fontb = font
    d.text((6, 6), title, fill=(255, 255, 120), font=fontb)
    for k, gid in enumerate(ids):
        cx = (k % cols) * CELL_W + 4
        cy = 26 + (k // cols) * CELL_H
        rec = data[FB + gid * 32: FB + gid * 32 + 32]
        px = render_glyph(rec)
        # 网格背景
        d.rectangle([cx, cy, cx + GW * SC, cy + GH * SC], fill=(12, 12, 16),
                    outline=(70, 70, 80))
        for r in range(GH):
            for c in range(GW):
                if px[r][c]:
                    d.rectangle([cx + c * SC + 1, cy + r * SC + 1,
                                 cx + (c + 1) * SC - 1, cy + (r + 1) * SC - 1],
                                fill=(245, 245, 235))
        d.text((cx + 2, cy + GH * SC + 3), '%02X' % gid, fill=(150, 200, 255), font=font)
    img.save(path)
    print('saved', path, img.size)

os.makedirs(OUT, exist_ok=True)
make_sheet(list(range(0x00, 0x50)), os.path.join(OUT, 'fontB_sheet_1.png'), title='fontB page66 ids 0x00-0x4F')
make_sheet(list(range(0x50, 0xA0)), os.path.join(OUT, 'fontB_sheet_2.png'), title='fontB page66 ids 0x50-0x9F')

# 同时输出 mainA 前 40 个作为对照校验
MA = 0x1D811
def make_sheetA(ids, path, cols=8, title=''):
    rows = (len(ids) + cols - 1) // cols
    W = cols * CELL_W + 4; H = rows * CELL_H + 30
    img = Image.new('RGB', (W, H), (30, 30, 34)); d = ImageDraw.Draw(img)
    try:
        font = ImageFont.truetype('arial.ttf', 13); fontb = ImageFont.truetype('arialbd.ttf', 15)
    except Exception:
        font = ImageFont.load_default(); fontb = font
    d.text((6, 6), title, fill=(255, 255, 120), font=fontb)
    for k, gid in enumerate(ids):
        cx = (k % cols) * CELL_W + 4; cy = 26 + (k // cols) * CELL_H
        rec = data[MA + gid * 32: MA + gid * 32 + 32]
        px = render_glyph(rec)
        d.rectangle([cx, cy, cx + GW * SC, cy + GH * SC], fill=(12, 12, 16), outline=(70, 70, 80))
        for r in range(GH):
            for c in range(GW):
                if px[r][c]:
                    d.rectangle([cx + c * SC + 1, cy + r * SC + 1,
                                 cx + (c + 1) * SC - 1, cy + (r + 1) * SC - 1], fill=(245, 245, 235))
        d.text((cx + 2, cy + GH * SC + 3), '%02X' % gid, fill=(150, 200, 255), font=font)
    img.save(path); print('saved', path, img.size)
make_sheetA(list(range(0x00, 0x28)), os.path.join(OUT, 'mainA_sheet_1.png'), title='mainA ids 0x00-0x27 (对照)')