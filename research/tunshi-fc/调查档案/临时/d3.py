import io,sys
sys.path.insert(0,'工具链')
import romtool as R
raw=io.open(r'D:/Desktop/吞食天地2 诸葛孔明传.nes','rb').read()
f0=int(sys.argv[1],16); n=int(sys.argv[2]); base=int(sys.argv[3],16)
cpu=base
for i in range(n):
    d=R.decode(raw,f0+i,cpu)
    if d is None:
        print('???? f=%06X'%(f0+i)); cpu+=1; continue
    print('f=%06X cpu=%04X  %-14s %s'%(f0+i,cpu,' '.join('%02X'%b for b in d['bytes']),R.fmt_insn(d)))
    cpu+=d['length']
