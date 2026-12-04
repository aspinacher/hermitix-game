import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# bank17: cpu -> f = 0x44010 + (cpu-0x8000)
BASE=0x10+17*0x4000
def disasm(cpu0,cpu1):
    c=cpu0
    while c<cpu1:
        f=BASE+(c-0x8000)
        d=R.decode(raw,f,c)
        if d is None:
            print('cpu=%04X f=%06X ???'%(c,f)); c+=1; continue
        print('cpu=%04X f=%06X  %-14s %s'%(c,f,' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
        c+=d['length']
disasm(int(sys.argv[1],16),int(sys.argv[2],16))
