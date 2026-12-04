# -*- coding: utf-8 -*-
# U-05 step8: 字库渲染（font1 f 0x1D810 / font2 f 0x1F810）+ 2bpp 统计核验
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
PGSZ = 0x2000

def glyph(gid, base):
    """gid 0..255 -> 32B; ROM 序 TL,BL,TR,BR -> 16x16 点阵"""
    b = data[base + gid*32: base + gid*32 + 32]
    tiles = [b[0:8], b[8:16], b[16:24], b[24:32]]
    rows = []
    for r in range(16):
        line = ''
        for (t, ox, oy) in ((0, 0, 0), (2, 8, 0), (1, 0, 8), (3, 8, 8)):
            y = r - oy
            if not (0 <= y < 8):
                line += '........'
                continue
            byte = tiles[t][y]
            line += ''.join('#' if (byte >> c) & 1 else '.' for c in range(7, -1, -1))
        rows.append(line)
    return rows, b

def stats(base, n, label):
    z = 0; tot = 0; nz = 0
    for i in range(n):
        b = data[base + i*32: base + i*32 + 32]
        z += b.count(0); tot += 32
        if any(b): nz += 1
    print('%s: base=0x%05X n=%d zero-rate=%.1f%% nonzero-items=%d' % (label, base, n, 100.0*z/tot, nz))

# page14 = 0x1C010 ; $9800 -> 0x1D810 (font1, 256 项 = 0x2000 -> 到 0x1F7F0)
F1 = 0x1D810
F2 = 0x1F810      # font2 基址（U-10 推导）
stats(F1, 256, 'font1')
stats(F2, 256, 'font2(假设)')
stats(0x20010, 256, 'font2后(0x20010)')
stats(0x21810, 256, 'font3?(0x21810)')

lo = int(sys.argv[1]); hi = int(sys.argv[2]); base = int(sys.argv[3], 16)
out = []
for gid in range(lo, hi):
    rows, b = glyph(gid, base)
    out.append('### glyph 0x%02X  base+0x%03X  bytes %s' % (gid, gid*32, ' '.join('%02X' % x for x in b)))
    out.extend('  ' + r for r in rows)
print('\n'.join(out))