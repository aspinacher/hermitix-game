#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""worldmap_render.py — 用解出的地图链渲染世界地图 PNG

链路: 网格格(D,F) → block(128B) → 64 tile 索引(8x8) → tile 表(4B: TL/BL/TR/BR)
      → 8x8 CHR 瓦片位图(16B) → 16x16 像素
group 选择: D<80 → group 0 ($D944: $0D<80 且 $48==0); D>=80 → group 7 ($D94C 强制)
CHR 源: 运行时 dump (跑测/chr_code.chr) 优先, ROM 正本 prg 0x37200 兜底
"""
import sys, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg


ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/素材库/maps'
DATA = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps'

raw = open(ROM, 'rb').read()
PRG = raw[0x10:]

# ---------- CHR 源：运行时 + ROM 正本合并 ----------
def load_chr():
    chrarr = bytearray(PRG[0x37200:0x37200 + 0x2000])
    for cand in (_os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '跑测', 'chr_code.chr'), _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '跑测', 'chr_title.chr')):
        if os.path.exists(cand):
            rt = bytearray(open(cand, 'rb').read())
            merged = bytearray(chrarr)
            for i in range(0x2000):
                if any(rt[i:i + 16]):
                    merged[i] = rt[i]
            chrarr = merged
            break
    return chrarr

CHR = load_chr()

# ---------- tile 表 ----------
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x1E, 0x1E, 0x1E, 0x20, 0x20, 0x20, 0x20,
        0x22, 0x22, 0x22, 0x22, 0x24, 0x24, 0x24, 0x24]

def tile_rec(g, idx):
    base = DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + 0x300 + idx * 4
    return list(PRG[base:base + 4])

def tile_rec_alt(g, idx):
    base = DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + idx * 4
    return list(PRG[base:base + 4])

TILE_TABLES = {g: [tile_rec(g, i) for i in range(256)] for g in range(16)}

# ---------- 网格 / 块 ----------
GRID_BASE = 0x32 * 0x2000 + 0x1000     # CPU $9000
NCOL, NROW = 128, 32

def grid_cell(D, F):
    off = GRID_BASE + D * 64 + F * 2
    return PRG[off], PRG[off + 1]

_block_cache = {}
def block(tb, bi):
    if (tb, bi) not in _block_cache:
        boff = tb * 0x2000 + bi * 64
        _block_cache[(tb, bi)] = PRG[boff:boff + 128]
    return _block_cache[(tb, bi)]

# ---------- 8x8 瓦片 → 8 行 ASCII（plane0 主） ----------
def tile_rows(t):
    rows = []
    for y in range(8):
        p0 = CHR[t * 16 + y]
        p1 = CHR[t * 16 + 8 + y]
        rows.append((p0, p1))
    return rows

# ---------- 16x16 像素块渲染（8x8 tile 索引） ----------
def render_cell_pixels(D, F, scale=1, use_attr_alt=True):
    """返回 16*scale x 16*scale 的像素数组（list of (r,g,b)）"""
    bi, tb = grid_cell(D, F)
    blk = block(tb, bi)
    g = 0 if D < 80 else 7
    tab = TILE_TABLES[g]
    # 空 tile（0x00）检查 CHR
    px = [[(0, 0, 0)] * (16 * scale) for _ in range(16 * scale)]
    # 颜色: plane0=1 -> #3C5A2E(草绿系), plane1=1 -> #1E3018, 3 -> #7A8B5A
    CMAP = {(0, 0): (0x18, 0x18, 0x28), (1, 0): (0x2E, 0x4A, 0x24),
            (0, 1): (0x7A, 0x8B, 0x5A), (1, 1): (0xF0, 0xF0, 0xD8)}
    for ty in range(8):
        for tx in range(8):
            ti = blk[ty * 8 + tx]
            attr = blk[64 + ty * 8 + tx]
            rec = tab[ti] if ti < 256 else [0, 0, 0, 0]
            if use_attr_alt and attr:
                rec = tile_rec_alt(g, ti)
            for qy in range(2):
                for qx in range(2):
                    t = rec[qy * 2 + qx]
                    rows = tile_rows(t)
                    for y in range(8):
                        p0, p1 = rows[y]
                        for x in range(8):
                            c = CMAP[((p0 >> (7 - x)) & 1, (p1 >> (7 - x)) & 1)]
                            oy = (ty * 2 + qy) * 8 + y
                            ox = (tx * 2 + qx) * 8 + x
                            if oy < 16 and ox < 16:
                                for sy in range(scale):
                                    for sx in range(scale):
                                        px[oy * scale + sy][ox * scale + sx] = c
    return px

def ascii_cell(D, F, use_attr_alt=True):
    bi, tb = grid_cell(D, F)
    blk = block(tb, bi)
    g = 0 if D < 80 else 7
    tab = TILE_TABLES[g]
    lines = [[] for _ in range(16)]
    for ty in range(8):
        for tx in range(8):
            ti = blk[ty * 8 + tx]
            rec = tab[ti] if ti < 256 else [0, 0, 0, 0]
            for qy in range(2):
                for qx in range(2):
                    t = rec[qy * 2 + qx]
                    for y in range(8):
                        p0 = CHR[t * 16 + y]
                        lines[(ty * 2 + qy) * 8 + y].append(
                            ''.join('#' if (p0 >> (7 - x)) & 1 else '.' for x in range(8)))
    return lines

def render_zones():
    """语义地形分区图: 每格按主导 tile_bank 上色 + 城带高亮"""
    from render import write_png
    ZC = {0x04: (0x4C, 0x6E, 0x3A), 0x18: (0xB0, 0x50, 0x30), 0x1A: (0x30, 0x60, 0xB0),
          0x1C: (0x2E, 0x5A, 0x2E), 0x24: (0xC8, 0xA8, 0x50), 0x26: (0x80, 0x70, 0x60),
          0x36: (0x90, 0x90, 0x90)}
    W, H = NCOL * 16, NROW * 16
    buf = [[None] * W for _ in range(H)]
    for D in range(NCOL):
        for F in range(NROW):
            bi, tb = grid_cell(D, F)
            c = ZC.get(tb, (0x60, 0x60, 0x60))
            # 覆写表命中(0x36 特殊块)以白点标记
            o = 0x32 * 0x2000 + 0x300 + bi
            if tb == 0x36 and PRG[o]:
                c = (0xFF, 0xFF, 0xFF)
            for y in range(16):
                row = buf[F * 16 + y]
                for x in range(16):
                    row[D * 16 + x] = c
    flat = bytearray()
    for line in buf:
        for c in line:
            flat += bytes(c if c else (0, 0, 0))
    write_png(os.path.join(OUT, 'world-map-zones.png'), W, H, bytes(flat))
    print('world-map-zones.png %dx%d' % (W, H))
    # 图例
    lines = ['图例:']
    for tb, c in sorted(ZC.items()):
        lines.append('  #%02X tile_bank → RGB(%d,%d,%d)' % (tb, c[0], c[1], c[2]))
    open(os.path.join(OUT, 'world-map-zones-legend.txt'), 'w').write('\n'.join(lines))
    print('\n'.join(lines))


if __name__ == '__main__':
    mode = sys.argv[1] if len(sys.argv) > 1 else 'overview'
    from render import write_png

    if mode == 'zones':
        render_zones()

    elif mode == 'overview':
        # 全图缩略: 128*16 x 32*16 = 2048x512
        W, H = NCOL * 16, NROW * 16
        buf = [[None] * W for _ in range(H)]
        for D in range(NCOL):
            for F in range(NROW):
                px = render_cell_pixels(D, F, scale=1)
                for y in range(16):
                    row = buf[F * 16 + y]
                    for x in range(16):
                        row[D * 16 + x] = px[y][x]
        flat = bytearray()
        for line in buf:
            for c in line:
                if c is None:
                    c = (0, 0, 0)
                flat += bytes(c)
        write_png(os.path.join(OUT, 'world-map-overview.png'), W, H, bytes(flat))
        print('world-map-overview.png %dx%d' % (W, H))

    elif mode == 'detail':
        D0, F0, Wc, Hc = [int(x) for x in sys.argv[2:6]]
        scale = int(sys.argv[6]) if len(sys.argv) > 6 else 2
        W, H = Wc * 16 * scale, Hc * 16 * scale
        buf = [[None] * W for _ in range(H)]
        for D in range(D0, D0 + Wc):
            for F in range(F0, F0 + Hc):
                px = render_cell_pixels(D, F, scale=scale)
                for y in range(16 * scale):
                    row = buf[(F - F0) * 16 * scale + y]
                    for x in range(16 * scale):
                        row[(D - D0) * 16 * scale + x] = px[y][x]
        flat = bytearray()
        for line in buf:
            for c in line:
                if c is None:
                    c = (0, 0, 0)
                flat += bytes(c)
        p = os.path.join(OUT, 'world-map-detail_%02d_%02d.png' % (D0, F0))
        write_png(p, W, H, bytes(flat))
        print(p, '%dx%d' % (W, H))

    elif mode == 'ascii':
        D, F = int(sys.argv[2]), int(sys.argv[3])
        for l in ascii_cell(D, F):
            print(''.join(l))
