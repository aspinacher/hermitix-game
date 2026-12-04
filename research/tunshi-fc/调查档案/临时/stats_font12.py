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
def d(start, end, label=''):
    print('=== %s  $%04X-$%04X ===' % (label, start, end))
    po = 39*0x4000 + (start-0xC000); a = start
    while a < end:
        dd = R.decode(prg, po, a)
        if dd is None:
            print('  $%04X f 0x%X: %02X ???' % (a, f(a), prg[po])); po+=1; a+=1; continue
        t = dd.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, f(a), ' '.join('%02X'%b2 for b2 in dd['bytes']), R.fmt_insn(dd), extra))
        po += dd['length']; a += dd['length']
d(0xC700, 0xC740, 'C720 MMC3 switch')
print()
d(0xC0B0, 0xC180, 'C0B0 tail of C000')
print()
# bank54 = 0x36 pointer table at page 108 offset 0x1E00
b54_lo = 0x10 + 108*0x2000 + 0x1E00
print('bank54 page108 lo array file 0x%X' % b54_lo)
lo = data[b54_lo:b54_lo+256]
hi = data[b54_lo+0x100:b54_lo+0x100+256]
ptrs = [lo[i]|hi[i]<<8 for i in range(256)]
print('first 64 ptrs:', [hex(p) for p in ptrs[:64]])
print('bytes 0..31 of ptr0 target:')
if ptrs[0]:
    # target in $8000-$BFFF of some bank; print raw at that prg offset guess
    p = ptrs[0]
    print('  ptr0 = $%04X' % p)
