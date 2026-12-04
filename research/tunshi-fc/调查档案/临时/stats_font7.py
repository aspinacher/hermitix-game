# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
# vectors: file 0x10 + 0x3FFA - 0x10 ... actually iNES vectors at file 0x3FFA-0x3FFFF -> prg 0x3FEA-0x3FEF
print('NMI  $%04X' % (prg[0x3FFA] | prg[0x3FFB]<<8))
print('RESET$%04X' % (prg[0x3FFC] | prg[0x3FFD]<<8))
print('IRQ  $%04X' % (prg[0x3FFE] | prg[0x3FFF]<<8))
def d(start, end, label=''):
    print('=== %s  $%04X-$%04X ===' % (label, start, end))
    po = 39*0x4000 + (start-0xC000); a = start
    while a < end:
        dd = R.decode(prg, po, a)
        if dd is None:
            print('  $%04X: %02X ???' % (a, prg[po])); po+=1; a+=1; continue
        t = dd.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, po+0x10, ' '.join('%02X'%b2 for b2 in dd['bytes']), R.fmt_insn(dd), extra))
        po += dd['length']; a += dd['length']
d(0xDA90, 0xDB60, 'DAD5 glyph-source setup')
print()
d(0xE440, 0xE4C0, 'E489 glyph-source setup 2')
