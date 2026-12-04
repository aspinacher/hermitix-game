# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
BASE_FILE = pg(14, 0x9800)     # 0x1D810
print('glyph table base file = 0x%X (page14 CPU $9800)' % BASE_FILE)
def glyph(idx):
    f = BASE_FILE + idx*32
    return data[f:f+32]
KNOWN = {0x10:'请',0x11:'输',0x12:'入',0x13:'你',0x14:'的',0x15:'记',0x16:'录',0x17:'码'}
def show(idx):
    g = glyph(idx)
    tl,bl,tr,br = g[0:8], g[8:16], g[16:24], g[24:32]
    print('--- idx 0x%02X (%3d) file 0x%X  期望=%s ---' % (idx, idx, BASE_FILE+idx*32, KNOWN.get(idx,'?')))
    for r in range(8):
        row = tl[r] | (tr[r]<<8)
        print('   ' + ''.join('*' if (row>>(15-b))&1 else '.' for b in range(16)))
    for r in range(8):
        row = bl[r] | (br[r]<<8)
        print('   ' + ''.join('*' if (row>>(15-b))&1 else '.' for b in range(16)))
for i in range(0x10,0x18):
    show(i)
