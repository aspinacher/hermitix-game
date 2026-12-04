# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
def hx(b, base=0, n=16):
    for i in range(0, len(b), n):
        print('  %06X: %s' % (base+i, ' '.join('%02X'%x for x in b[i:i+n])))
print('--- raw bank39 file 0x9E4B0-0x9E520 ---')
print('  $E4B0..E520 -> file 0x9E4C0..0x9E530')
# convert cpu->file: file = 0x10 + 39*0x4000 + (cpu-0xC000)
def f(a): return 0x10 + 39*0x4000 + (a-0xC000)
print('  file 0x%X' % f(0xE4B0))
seg = data[f(0xE4B0):f(0xE530)]
hx(seg, f(0xE4B0))
print()
print('--- pointer arrays $9E00(lo)/$9F00(hi), 256 entries ---')
lo = data[f(0x9E00):f(0x9E00)+256]
hi = data[f(0x9F00):f(0x9F00)+256]
ptrs = [ (lo[i] | hi[i]<<8) for i in range(256) ]
nz = [(i,p) for i,p in enumerate(ptrs) if p != 0]
print('nonzero: %d / 256' % len(nz))
for i,p in nz[:80]:
    print('   [%3d] $%3d -> $%04X   (file 0x%X)' % (i, i, p, 0x10+39*0x4000+(p-0xC000) if p>=0xC000 else -1))
print('...')
for i,p in nz[80:]:
    print('   [%3d] -> $%04X' % (i, p))
