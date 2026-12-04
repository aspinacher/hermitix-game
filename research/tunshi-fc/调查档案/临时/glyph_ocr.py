#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""glyph_ocr.py — 把 32B 汉字记录渲染成 16x16 ASCII 位图, 逐个眼辨字符。

布局约定(glyph-mapping.md): 32B = TL(8)+BL(8)+TR(8)+BR(8), 1bpp LSB-first。
NES 瓦片占 16B: plane1 = 前 8B, plane2 = 后 8B。
因此 32B 记录 既能按 (TL,BL)->瓦片0 / (TR,BR)->瓦片1 解读(2 瓦片),
也能按 4 个 8B 各自成瓦片(plane2 全零)解读(4 瓦片) —— 由上传例程决定。
本脚本两版都画, 供交叉验证。
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)
    print(s)


def rows8(b):
    """8 字节 -> 8 行字符串 (# = 前景)"""
    out = []
    for y in range(8):
        v = b[y]
        out.append(''.join('#' if (v >> x) & 1 else '.' for x in range(8)))
    return out


def art16(rec):
    """32B -> 16 行(每行 16 列): 左 8 列 = TL(y0-7)/BL(y8-15), 右 8 列 = TR/BR"""
    tl = rows8(rec[0:8]); bl = rows8(rec[8:16])
    tr = rows8(rec[16:24]); br = rows8(rec[24:32])
    for y in range(8):
        yield tl[y] + ' ' + tr[y]
    for y in range(8):
        yield bl[y] + ' ' + br[y]


def art_4tile(b8):
    for r in rows8(b8):
        yield r


def rec(off, n=32):
    return prg[off:off + n]


GROUPS = {
    '组1(prg 页30/31, 记录码标题字库)': [
        ('请', 0x3FA10), ('输', 0x3FA30), ('入', 0x3FAF0), ('你', 0x3FB10),
        ('的', 0x3FB30), ('记', 0x3FB50), ('录', 0x3FB70), ('码', 0x3FB90)],
    '组2(prg 页66, 另一散点)': [
        ('请', 0x83370), ('输', 0x96650), ('入', 0x84390), ('你', 0x88510),
        ('的', 0x82930), ('记', 0x84350), ('录', 0x84730)],
}

P('=== 32B 记录 16x16 渲染(TL|TR / BL|BR) ===')
for gname, items in GROUPS.items():
    P()
    P('--- %s ---' % gname)
    for ch, off in items:
        r = rec(off)
        P()
        P('[%s] prg 0x%X  file 0x%X' % (ch, off, off + 0x10))
        for line in art16(r):
            P('  ' + line)

P()
P('=== 帧128-130 实际上传的三个 32B 记录(prg 页66) 16x16 渲染 ===')
for off, note in ((0x84330, '帧128/208 ppu $1100 / $11C0 (未列入已知散点)'),
                  (0x84350, '帧129/209 ppu $1140; 帧212 ppu $12C0'),
                  (0x84730, '帧130/213 ppu $1180')):
    r = rec(off)
    P()
    P('prg 0x%X file 0x%X  %s' % (off, off + 0x10, note))
    for line in art16(r):
        P('  ' + line)

P()
P('=== 标题 LOGO 相关: prg 0x37200-0x37FFF 前 512B 的 32B 记录抽样 ===')
for off in range(0x37200, 0x37400, 0x20):
    r = rec(off)
    nz = sum(1 for b in r if b)
    if nz >= 8:
        P('prg 0x%X (非零 %d/32):' % (off, nz))
        for line in art16(r):
            P('  ' + line)
        P()

P()
P('=== 数字 0-9 (prg 0x1D400+d*8) 8x8 渲染 ===')
for d in range(10):
    b = prg[0x1D400 + d * 8:0x1D400 + d * 8 + 8]
    P('[%d] prg 0x%X file 0x%X: %s' % (d, 0x1D400 + d * 8, 0x1D410 + d * 8,
                                       ' '.join('%02X' % x for x in b)))
    for r in rows8(b):
        P('  ' + r)
    P()

open(os.path.join(HERE, 'glyph_ocr.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
P('[written] 调查档案/临时/glyph_ocr.txt')