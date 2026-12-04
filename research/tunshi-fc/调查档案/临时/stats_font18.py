# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
BASE = pg(14,0x9800)   # 0x1D810
ALT  = pg(14,0xB800)   # 0x1F810
print('base $9800 -> file 0x%X ; alt base $B800 -> file 0x%X' % (BASE, ALT))
# extent check
nz = 0
for i in range(BASE, BASE+0x3000):
    if data[i] != 0: nz = i
print('first nonzero up to 0x%X within base+0x3000' % nz)
for o in range(0, 0x3000, 0x400):
    w = data[BASE+o:BASE+o+0x400]
    print('  $9800+0x%04X f 0x%X: zero=%3d%% distinct=%3d' % (o, BASE+o, 100*w.count(0)//len(w), len(set(w))))
print()
print('--- ALT base $B800 region ---')
for o in range(0, 0x400, 0x100):
    w = data[ALT+o:ALT+o+0x100]
    print('  $B800+0x%04X f 0x%X: zero=%3d%% distinct=%3d' % (o, ALT+o, 100*w.count(0)//len(w), len(set(w))))
# render all 256 glyphs -> file
out = open('font_ascii.txt','w')
for idx in range(256):
    f = BASE + idx*32
    g = data[f:f+32]
    tl,bl,tr,br = g[0:8],g[8:16],g[16:24],g[24:32]
    out.write('### tile 0x%02X (%3d)  file 0x%X  bytes %s\n' % (idx, idx, f, ' '.join('%02X'%x for x in g)))
    for r in range(8):
        row = tl[r] | (tr[r]<<8)
        out.write('  ' + ''.join('#' if (row>>(15-b))&1 else '.' for b in range(16)) + '\n')
    for r in range(8):
        row = bl[r] | (br[r]<<8)
        out.write('  ' + ''.join('#' if (row>>(15-b))&1 else '.' for b in range(16)) + '\n')
    out.write('\n')
out.close()
print()
print('wrote font_ascii.txt (%d glyphs)' % 256)
