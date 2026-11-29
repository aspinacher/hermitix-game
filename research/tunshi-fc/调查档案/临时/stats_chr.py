import glob, sys
sys.path.insert(0,'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
ROM=glob.glob('D:/Desktop/*.nes')[0]
data=open(ROM,'rb').read(); prg=data[0x10:]
B=0x10+39*0x4000
def dis(a0,a1,label=''):
    f=B+a0-0xC000; a=a0
    print('=== %s bank39 $%04X-$%04X (file 0x%05X-0x%05X)'%(label,a0,a1,f,0x10+39*0x4000+a1-0xC000))
    while a<=a1:
        d=R.decode(prg,f,a)
        if d is None: print('  C:%04X <?? %02X>'%(a,prg[f])); f+=1;a+=1;continue
        print('  C:%04X  %-14s %s'%(a,' '.join('%02X'%b for b in d['bytes']),R.fmt_insn(d)))
        f+=d['length']; a+=d['length']
dis(0xC5E0,0xC660,'CHR upload cluster')
