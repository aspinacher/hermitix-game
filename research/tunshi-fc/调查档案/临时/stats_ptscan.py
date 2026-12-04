import io
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# find runs of >=64 consecutive u16 LE in [A000,BFFF]
best=[]
i=0x10
run=[]; runs=[]
while i+2<=len(raw)-0x10:
    v=raw[i]|(raw[i+1]<<8)
    if 0xA000<=v<=0xBFFF:
        run.append((i,v))
        if len(run)>=64: runs.append(list(run))
    else:
        run=[]
    i+=2
# keep longest
out=[]
for r in runs:
    if out and r[0][0]==out[-1][-1][0]+2: out[-1]=r
    else: out.append(r)
print('runs>=64:',len(out))
for r in out:
    lo=min(x[1] for x in r); hi=max(x[1] for x in r)
    print('start f=%06X len=%d range=%04X-%04X  first16=%s'%(r[0][0],len(r),lo,hi,' '.join('%04X'%v for _,v in r[:16])))
