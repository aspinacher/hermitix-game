import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# dump page54 $9E00 (f 6DE10) and $9F00 (f 6E010)
for name,off in (('LO@9E00',0x6DE10),('HI@9F00',0x6E010)):
    d=raw[off:off+48]
    print(name, ' '.join('%02X'%b for b in d))
print()
# maximal runs of u16 LE in [A000,BFFF]
i=0x10; runs=[]; run=[]
while i+2<=len(raw)-0x10:
    v=raw[i]|(raw[i+1]<<8)
    if 0xA000<=v<=0xBFFF: run.append((i,v))
    else:
        if len(run)>=100: runs.append(list(run))
        run=[]
    i+=2
if len(run)>=100: runs.append(list(run))
print('maximal runs >=100:', len(runs))
for r in runs[:25]:
    vals=[v for _,v in r]
    inc=sum(1 for a,b in zip(vals,vals[1:]) if b>=a)
    print('f=%06X len=%d range=%04X-%04X distinct=%d increasing=%d first8=%s'%(r[0][0],len(r),min(vals),max(vals),len(set(vals)),inc,' '.join('%04X'%v for v in vals[:8])))
