import glob, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM,'rb').read(); prg = data[0x10:]
B = 0x10 + 20*0x4000
def d(cpu, ln):
    f = B + cpu - 0x8000
    print('== bank20 $%04X file 0x%05X-%05X'%(cpu,f,f+ln-1))
    for i in range(0,ln,16):
        print('  $%04X %05X  %s'%(cpu+i,f+i,' '.join('%02X'%b for b in prg[f+i:f+i+16])))
d(0xAD00, 0x100)
print()
def dis(a0,a1):
    f=B+a0-0x8000; a=a0
    print('=== code $%04X-$%04X'%(a0,a1))
    while a<=a1:
        dd=R.decode(prg,f,a)
        if dd is None: print('  C:%04X <??>'%a); f+=1;a+=1;continue
        print('  C:%04X  %-14s %s'%(a,' '.join('%02X'%b for b in dd['bytes']),R.fmt_insn(dd)))
        f+=dd['length']; a+=dd['length']
dis(0x9EE0,0x9F30)
dis(0xA010,0xA060)
