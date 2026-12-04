# -*- coding: utf-8 -*-
# U-05 step8c: 紧凑并排渲染（4 个/行），便于批量认字
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()

def glyph_rows(off):
    b = data[off:off+32]
    TL, BL, TR, BR = b[0:8], b[8:16], b[16:24], b[24:32]
    rows = []
    for r in range(16):
        l = (TL if r < 8 else BL)[r % 8]
        rt = (TR if r < 8 else BR)[r % 8]
        rows.append(''.join('#' if (l >> c) & 1 else '.' for c in range(7, -1, -1)) +
                    ''.join('#' if (rt >> c) & 1 else '.' for c in range(7, -1, -1)))
    return rows

def block(base, lo, hi, per=4):
    out = []
    for s in range(lo, hi, per):
        ids = list(range(s, min(s+per, hi)))
        if not ids: break
        grids = [glyph_rows(base + g*32) for g in ids]
        out.append(' | '.join('g%02X' % g for g in ids))
        for r in range(16):
            out.append(' | '.join(grids[i][r] for i in range(len(ids))))
        out.append('')
    print('\n'.join(out))

if __name__ == '__main__':
    base = int(sys.argv[1], 16); lo = int(sys.argv[2], 0); hi = int(sys.argv[3], 0)
    block(base, lo, hi)