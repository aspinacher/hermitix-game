import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# RAM map: RAM $5100-X = f 0x80010+X  -> cpu mirrored
def show(cpu,endcpu):
    f0=0x80010+(cpu-0x5100)
    c=cpu
    while c<endcpu:
        d=R.decode(raw,f0+(c-cpu),c)
        if d is None:
            print('cpu=%04X f=%06X ???'%(c,f0+(c-cpu))); c+=1; continue
        print('cpu=%04X f=%06X  %-14s %s'%(c,f0+(c-cpu),' '.join('%02X'%b for b in d['bytes']),R.fmt_insn(d)))
        c+=d['length']
show(0x541C,0x5470)
print('---- 5443 ----')
show(0x5443,0x5460)
