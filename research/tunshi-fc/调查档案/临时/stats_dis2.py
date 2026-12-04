import glob, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
prg = data[0x10:]

def dis(bank, start, end):
    foff = 0x10 + bank*0x4000 + start - 0x8000
    a = start
    print('=== bank%d cpu $%04X-$%04X  file 0x%05X-0x%05X' % (bank, start, end, foff, 0x10+bank*0x4000+end-0x8000))
    while a <= end:
        d = R.decode(prg, foff, a)
        if d is None:
            print('  C:%04X  <undecoded %02X>' % (a, prg[foff]))
            foff += 1; a += 1
            continue
        print('  C:%04X  %-14s %s' % (a, ' '.join('%02X' % b for b in d['bytes']), R.fmt_insn(d)))
        foff += d['length']; a += d['length']

for s,e in [(0x8580,0x85F0),(0x86F0,0x8770),(0x8850,0x88B0)]:
    dis(11, s, e); print()
