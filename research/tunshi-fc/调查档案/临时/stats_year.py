import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# find increasing runs of u16 LE in [0,400] with >=20 entries and distinct>=15
runs=[]; run=[]
for i in range(0x10,len(raw)-2,1):
    v=raw[i]|(raw[i+1]<<8)
    if 0<=v<=400:
        run.append((i,v))
    else:
        if len(run)>=20 and len(set(x[1] for x in run))>=15: runs.append(list(run))
        run=[]
if len(run)>=20: runs.append(run)
print('candidate year/sequence runs:',len(runs))
for r in runs[:40]:
    vals=[v for _,v in r]
    inc=sum(1 for a,b in zip(vals,vals[1:]) if b>a)
    print('f=%06X len=%d range=%d..%d distinct=%d inc=%d  vals=%s'%(r[0][0],len(r),min(vals),max(vals),len(set(vals)),inc,vals[:24]))
