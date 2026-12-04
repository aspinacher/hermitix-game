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
        dd = R.decode(prg, po, a)
        if dd is None:
            print('  $%04X f 0x%X: %02X ???' % (a, po+0x10, prg[po])); po+=1; a+=1; continue
        t = dd.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, po+0x10, ' '.join('%02X'%b2 for b2 in dd['bytes']), R.fmt_insn(dd), extra))
        po += dd['length']; a += dd['length']
d(0x9DF40, 0x9E010, 'A: fixed bank $DF40-$E000 (mode0 call site 1)')
print()
d(0x52780, 0x52920, 'B: bank20 $0000-... (mode0 call site prg 0x5289D/$528AD)')
