#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_decode.py — 静态解码 boot 2bpp 图集(0x37210) 与外星科技汉字字表(0x1D810),导出 PNG + 编目 CSV。
瓦片像素: pixel=(hi_bit<<1)|lo_bit; 字表仅 plane0(1bpp), plane1=0。
"""
import os, sys, csv
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import render
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/素材库/boot-chr'
DATA = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表'
raw = open(ROM, 'rb').read()
os.makedirs(OUT, exist_ok=True)

def tile_rows(bs, off):
    """2bpp 瓦片 16B → 8 行 x8 色号(0-3)。"""
    rows = []
    for r in range(8):
        lo = bs[off + r]; hi = bs[off + 8 + r]
        rows.append([(((lo >> c) & 1) | (((hi >> c) & 1) << 1)) for c in range(7, -1, -1)])
    return rows

def tile_rows_plane0(bs, off):
    """仅 plane0 的 8×8 (1bpp) → 8 行 x8 (0/1)。"""
    return [[((bs[off + r] >> c) & 1) for c in range(7, -1, -1)] for r in range(8)]

def gray_put(dst, W, ox, oy, rows, scale, pal2):
    for r in range(8):
        for c in range(8):
            rgb = pal2[rows[r][c]]
            for yy in range(scale):
                for xx in range(scale):
                    Wx = ((oy + r*scale + yy) * W + ox + c*scale + xx) * 3
                    dst[Wx:Wx+3] = rgb

# 2bpp 四级灰度(黑/深灰/浅灰/白)看轮廓
GRAY4 = [bytes((20,20,20)), bytes((90,90,90)), bytes((170,170,170)), bytes((245,245,245))]
GRAY2 = [bytes((20,20,20)), bytes((245,245,245))]   # 字表 1bpp: 黑/白

# ---------------- 1) boot 2bpp 图集 0x37210 (3584B = 224 瓦片) ----------------
BOOT_OFF, BOOT_LEN = 0x37210, 0xE00
boot = raw[BOOT_OFF:BOOT_OFF+BOOT_LEN]
nT = BOOT_LEN // 16          # 224
print('boot tiles=%d' % nT)
# 总瓦片表: 16 列
SCALE = 3
colsn, rowsN = 16, (nT + 15)//16
W, H = colsn*8*SCALE, rowsN*8*SCALE
dst = bytearray(W*H*3)
for i in range(nT):
    tr = tile_rows(boot, i*16)
    gray_put(dst, W, (i%colsn)*8*SCALE, (i//colsn)*8*SCALE, tr, SCALE, GRAY4)
render.write_png(os.path.join(OUT, 'boot_2bpp_tilesheet_0-223.png'), W, H, dst)
print('wrote boot_2bpp_tilesheet_0-223.png %dx%d' % (W, H))

# ---------------- 2) 字表 0x1D810 (256 汉字 x 32B, TL,BL,TR,BR plane0) ----------------
FONT_OFF, FONT_GLYPHS = 0x1D810, 256
font = raw[FONT_OFF:FONT_OFF+FONT_GLYPHS*32]
# 2a) 每个汉字按 CPU 序 TL,BL,TR,BR 拼 16x16: 顶行=TL(左)+TR(右), 底行=BL+BR
gcols, grows = 16, 16
SCALE2 = 2
W2, H2 = gcols*16*SCALE2, grows*16*SCALE2
dst2 = bytearray(W2*H2*3)
def compose_glyph(font, g):
    TL = tile_rows_plane0(font, g*32+0)
    BL = tile_rows_plane0(font, g*32+8)
    TR = tile_rows_plane0(font, g*32+16)
    BR = tile_rows_plane0(font, g*32+24)
    top = [TL[r] + TR[r] for r in range(8)]
    bot = [BL[r] + BR[r] for r in range(8)]
    return top + bot  # 16 行 x 16
for g in range(FONT_GLYPHS):
    grid = compose_glyph(font, g)
    ox = (g % gcols)*16*SCALE2; oy = (g // gcols)*16*SCALE2
    for r in range(16):
        for c in range(16):
            rgb = GRAY2[grid[r][c]]
            for yy in range(SCALE2):
                for xx in range(SCALE2):
                    Wc = ((oy + r*SCALE2 + yy)*W2 + ox + c*SCALE2 + xx)*3
                    dst2[Wc:Wc+3] = rgb
render.write_png(os.path.join(OUT, 'font_han_glyphs_256.png'), W2, H2, dst2)
print('wrote font_han_glyphs_256.png %dx%d' % (W2, H2))

# 2b) 字表也导出为 CHR 4-瓦片连续表(plane0+plane1=0 → 16B/瓦片), 供 NES 查
chr_font = bytearray()
for g in range(FONT_GLYPHS):
    for t in range(4):
        p0 = font[g*32 + t*8: g*32 + t*8 + 8]
        chr_font += p0 + bytes(8)   # plane1 = 0
# 1024 tiles -> 32 列
f_tiles = len(chr_font)//16
fcols, frowsN = 32, (f_tiles+31)//32
W3, H3 = fcols*8*3, frowsN*8*3
dst3 = bytearray(W3*H3*3)
for i in range(f_tiles):
    tr = tile_rows(chr_font, i*16)
    gray_put(dst3, W3, (i%fcols)*8*3, (i//fcols)*8*3, tr, 3, GRAY4)
render.write_png(os.path.join(OUT, 'font_aschr_tilesheet.png'), W3, H3, dst3)
print('wrote font_aschr_tilesheet.png %dx%d tiles=%d' % (W3, H3, f_tiles))
print('DONE')