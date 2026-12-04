import io, sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
FIX=0x9C010
def foff(cpu): return FIX+(cpu-0xC000)
cpu=int(sys.argv[1],16); n=int(sys.argv[2]) if len(sys.argv)>2 else 60
for i in range(n):
    o=foff(cpu+i) if False else None
# linear
cpu0=int(sys.argv[1],16)
cpu=cpu0
cnt=0
while cnt<n:
    d=R.decode(raw,foff(cpu),cpu)
    if d is None:
        print('%04X  %-14s ???'%(cpu,' '.join('%02X'%raw[foff(cpu):][0]))); cpu+=1; cnt+=1; continue
    print('%04X  %-14s %-32s ; f=%06X'%(cpu,' '.join('%02X'%b for b in d['bytes']), R.fmt_insn(d), foff(cpu)))
    cpu+=d['length']; cnt+=1
