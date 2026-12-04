import glob, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM=glob.glob(romcfg.resolve_rom('original'))[0]
data=open(ROM,'rb').read(); prg=data[0x10:]
B=0x10+17*0x4000
f=B+0xA84B-0x8000
print('== bank17 $A84B file 0x%05X'%f)
raw=prg[f:f+0x60]
print('  bytes:', ' '.join('%02X'%b for b in raw))
v=[raw[i]|(raw[i+1]<<8) for i in range(0,len(raw)-1,2)]
print('  u16LE:', v)
print('  diffs:', [v[i+1]-v[i] for i in range(len(v)-1)])
print()
def dis(a0,a1):
    ff=B+a0-0x8000; a=a0
    print('=== code $%04X-$%04X'%(a0,a1))
    while a<=a1:
        dd=R.decode(prg,ff,a)
        if dd is None: print('  C:%04X <??>'%a); ff+=1;a+=1;continue
        print('  C:%04X  %-14s %s'%(a,' '.join('%02X'%b for b in dd['bytes']),R.fmt_insn(dd)))
        ff+=dd['length']; a+=dd['length']
dis(0xA3E0,0xA420)
