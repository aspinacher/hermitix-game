# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
def d(start_prg, end_prg, label=''):
    print('=== %s  prg 0x%X-0x%X  (file 0x%X-0x%X) ===' % (label, start_prg, end_prg, start_prg+0x10, end_prg+0x10))
    b = start_prg // 0x4000
    cpu = (0xC000 + (start_prg - 39*0x4000)) if b == 39 else (0x8000 + (start_prg - b*0x4000))
    po = start_prg; a = cpu
    while po < end_prg:
        d = R.decode(prg, po, a)
        if d is None:
            print('  $%04X f 0x%X: %02X ???' % (a, po+0x10, prg[po])); po+=1; a+=1; continue
        t = d.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, po+0x10, ' '.join('%02X'%b2 for b2 in d['bytes']), R.fmt_insn(d), extra))
        po += d['length']; a += d['length']
d(0x9C2C0, 0x9C3A0, 'A: bank39 $C2C0-$C3A0')
print()
d(0x9EF60, 0x9F040, 'B: bank39 $EF60-$F040')
