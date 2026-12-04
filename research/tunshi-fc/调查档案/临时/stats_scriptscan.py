import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# heuristic: find runs where first bytes of consecutive 2..5-byte records are in 0x00..0x0F
best=[]
for bank in range(29,38):
    start=0x10+bank*0x4000; end=start+0x4000
    for stride in (2,3,4,5,6):
        i=start
        cnt=0; runstart=None
        while i<end-stride:
            b=raw[i]
            if 0<=b<=0x0F:
                if runstart is None: runstart=i
                cnt+=1
                i+=stride
            else:
                if cnt>=60: best.append((bank,runstart,cnt,stride,i))
                cnt=0; runstart=None; i+=1
        if cnt>=60: best.append((bank,runstart,cnt,stride,i))
# dedupe
seen={}
for b in best:
    k=(b[0],b[1]//0x40)
    if k not in seen or b[2]>seen[k][2]: seen[k]=b
for b in sorted(seen.values(), key=lambda x:-x[2])[:25]:
    bank,rs,cnt,stride,iend=b
    print('bank=%d f=%06X stride=%d hits=%d (%d bytes) entropy-check first24=%s'%(bank,rs,stride,cnt,(iend-rs),' '.join('%02X'%x for x in raw[rs:rs+min(24,stride*6)])))
