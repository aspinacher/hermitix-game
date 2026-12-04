import glob, hashlib, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
prg = data[0x10:]

def dis(bank, start, end):
    print('=== bank%d cpu $%04X-$%04X (file 0x%05X-0x%05X)' %
          (bank, start, end, 0x10 + bank*0x4000 + start - 0x8000, 0x10 + bank*0x4000 + end - 0x8000))
    foff = 0x10 + bank*0x4000 + start - 0x8000
    a = start
    while a <= end:
        d = R.decode(prg, foff, a)
        print('  C:%04X  %-14s %s' % (a, ' '.join('%02X' % b for b in d['bytes']), R.fmt_insn(d)))
        foff += d['length']; a += d['length']

dis(20, 0xAFA0, 0xB040)
print()
dis(11, 0x8580, 0x85E0)
print()
dis(11, 0x8700, 0x8760)
print()
dis(11, 0x8860, 0x88A0)