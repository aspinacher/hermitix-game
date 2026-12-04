import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
LO=0x6DE10; HI=0x6DF10; B37=0x6E010
START=0x6E0F0; END=0x6FD25
ptr=[(raw[HI+i]<<8)|raw[LO+i] for i in range(256)]
pf=[B37+(p-0xA000) for p in ptr]
recs=[]; off=START
while off<END:
    j=off
    while j<END and raw[j]!=0xFF: j+=1
    if j>=END: break
    recs.append((off,j)); off=j+1
pidx={p:i for i,p in enumerate(pf)}
print('%-6s %-4s %-4s %s'%('off','len','pidx','bytes'))
for a,b in recs[:60]:
    d=raw[a:b+1]
    print('%06X %-4d %-4s %s'%(a,len(d),pidx.get(a,'-'),' '.join('%02X'%x for x in d)))
print('---- length vs first byte ----')
c=collections.Counter((len(raw[a:b+1]),raw[a]) for a,b in recs)
for k,v in sorted(c.items()):
    print('len=%d first=%02X count=%d'%(k[0],k[1],v))
print('---- pointer index -> target length ----')
cc=collections.Counter()
for i,p in enumerate(pf):
    for a,b in recs:
        if a==p: cc[b-a+1]+=1; break
print(cc)
