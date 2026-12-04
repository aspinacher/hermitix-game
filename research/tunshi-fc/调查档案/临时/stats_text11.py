import io,collections,json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
LO=0x6DE10; HI=0x6DF10; B37=0x6E010
START=0x6E0F0; END=0x6FD25
ptr=[(raw[HI+i]<<8)|raw[LO+i] for i in range(256)]
pf=[B37+(p-0xA000) for p in ptr]
# linear split from START to END at FF
recs=[]; off=START
while off<END:
    j=off
    while j<END and raw[j]!=0xFF: j+=1
    if j>=END: break
    recs.append((off,j))   # inclusive FF
    off=j+1
print('stream records:',len(recs))
print('first 12 stream recs:',[(hex(a),b-a+1) for a,b in recs[:12]])
# check pointer alignment
mis=0
for i,p in enumerate(pf):
    if p<START or p>END: print('ptr out of range',i,hex(p)); mis+=1; continue
    if p not in [a for a,b in recs]:
        pass
starts=set(a for a,b in recs)
ok=sum(1 for p in pf if p in starts)
print('pointers landing on a stream record start: %d/256'%ok)
# what do the non-matching point to?
bad=[(i,hex(p)) for i,p in enumerate(pf) if p not in starts][:10]
print('non-landing:',bad)
# length histogram
h=collections.Counter(b-a+1 for a,b in recs)
print('len hist:',sorted(h.items())[:20])
