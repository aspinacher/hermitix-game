# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
def f39(cpu): return 0x10 + 39*0x4000 + (cpu - 0xC000)
def d39(start, end):
    po = 39*0x4000 + (start-0xC000); a = start
    while a < end:
        d = R.decode(prg, po, a)
        if d is None:
            print('  $%04X f 0x%X: %02X ???' % (a, f39(a), prg[po])); po+=1; a+=1; continue
        print('  $%04X f 0x%X: %-16s %s' % (a, f39(a), ' '.join('%02X'%b for b in d['bytes']), R.fmt_insn(d)))
        po += d['length']; a += d['length']
d39(0xC535, 0xC5B0)
