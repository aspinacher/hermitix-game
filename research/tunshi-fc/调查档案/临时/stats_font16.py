# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
BASE = pg(14,0x9800)
def show(idx, chunks=(0,8,16,24)):
    g = data[BASE+idx*32: BASE+idx*32+32]
    a,b,c,d = [g[chunks[0]:chunks[0]+8], g[chunks[1]:chunks[1]+8], g[chunks[2]:chunks[2]+8], g[chunks[3]:chunks[3]+8]]
    print('--- 0x%02X (%3d) f 0x%X ---' % (idx, idx, BASE+idx*32))
    for r in range(8):
        row = a[r] | (c[r]<<8)
        print('   ' + ''.join('*' if (row>>(15-b2))&1 else '.' for b2 in range(16)))
    for r in range(8):
        row = b[r] | (d[r]<<8)
        print('   ' + ''.join('*' if (row>>(15-b2))&1 else '.' for b2 in range(16)))
print('### bank12 0x31880-0x318E0 (team-lead anchor region) ###')
f12 = 0x10 + 12*0x4000 + (0x31880-0x8000)
for i in range(0x31880, 0x318E0, 16):
    print('  0x%X: %s' % (i, ' '.join('%02X'%x for x in data[0x10+12*0x4000+(i-0x8000):0x10+12*0x4000+(i-0x8000)+16])))
print()
print('### glyphs 0x00-0x0F ###')
for i in range(0x00,0x10):
    show(i)
