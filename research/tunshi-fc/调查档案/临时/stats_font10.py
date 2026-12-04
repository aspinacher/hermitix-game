# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
def f(a): return 0x10 + 39*0x4000 + (a-0xC000)
def scan(pats, label):
    print('=== %s ===' % label)
    for name, pat in pats.items():
        hits=[]; i=0
        while True:
            i = prg.find(pat, i)
            if i<0: break
            b = i//0x4000
            if b==39: hits.append(i)
            i+=1
        print(' %-12s %d' % (name, len(hits)))
        for h in hits:
            print('    cpu $%04X f 0x%X' % (0xC000+(h-39*0x4000), h+0x10))
scan({'STA $39':bytes([0x85,0x39]),'STX $39':bytes([0x86,0x39]),'STY $39':bytes([0x84,0x39]),
      'STA $3A':bytes([0x85,0x3A]),'STX $3A':bytes([0x86,0x3A]),'STY $3A':bytes([0x84,0x3A]),
      'STA $3B':bytes([0x85,0x3B]),'STX $3B':bytes([0x86,0x3B]),'STY $3B':bytes([0x84,0x3B]),
      'STA $3C':bytes([0x85,0x3C]),'STX $3C':bytes([0x86,0x3C]),'STY $3C':bytes([0x84,0x3C]),
      'STA $3E':bytes([0x85,0x3E]),'STA $3D':bytes([0x85,0x3D]),'STA $3F':bytes([0x85,0x3F])}, 'zp $39-$3F stores (bank39 only)')
