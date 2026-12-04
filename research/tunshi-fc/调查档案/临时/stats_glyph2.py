# -*- coding: utf-8 -*-
# U-05 step8b: 修正版字库渲染（ROM 序 TL,BL,TR,BR；1bpp 8B/tile）
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()

def glyph_rows(b):
    """b = 32B : [TL BL TR BR] 各 8B plane0 -> 16x16 行列"""
    TL, BL, TR, BR = b[0:8], b[8:16], b[16:24], b[24:32]
    rows = []
    for r in range(16):
        left = (TL if r < 8 else BL)[r % 8]
        right = (TR if r < 8 else BR)[r % 8]
        line = ''.join('#' if (left >> c) & 1 else '.' for c in range(7, -1, -1))
        line += ''.join('#' if (right >> c) & 1 else '.' for c in range(7, -1, -1))
        rows.append(line)
    return rows

def show(base, lo, hi, label=''):
    print('===== %s base=0x%05X  glyphs 0x%02X-0x%02X =====' % (label, base, lo, hi-1))
    for gid in range(lo, hi):
        b = data[base + gid*32: base + gid*32 + 32]
        print('--- gid 0x%02X  off 0x%05X  hex %s' % (gid, base + gid*32, ' '.join('%02X' % x for x in b)))
        for r in glyph_rows(b):
            print('  ' + r)

if __name__ == '__main__':
    a = sys.argv
    base = int(a[1], 16); lo = int(a[2], 0); hi = int(a[3], 0)
    lbl = a[4] if len(a) > 4 else ''
    show(base, lo, hi, lbl)