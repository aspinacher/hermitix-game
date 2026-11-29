import io,sys
sys.path.insert(0,'工具链')
import romtool as R
raw=io.open(r'D:/Desktop/吞食天地2 诸葛孔明传.nes','rb').read()
FIX=0x9C010
def foff(cpu): return FIX+(cpu-0xC000)
cpu0=int(sys.argv[1],16); cpu1=int(sys.argv[2],16)
c=cpu0
while c<cpu1:
    d=R.decode(raw,foff(c),c)
    if d is None:
        print('cpu=%04X f=%06X ???'%(c,foff(c))); c+=1; continue
    print('cpu=%04X f=%06X  %-14s %s'%(c,foff(c),' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
    c+=d['length']
