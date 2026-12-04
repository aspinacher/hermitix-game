import io
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
boot=[0x00,0x27,0x38,0x02,0x0F,0x17,0x27,0x02,0x0F,0x20,0x32,0x22,0x0F,0x00,0x10,0x20,0x0F,0x00,0x00,0x00]
pat=bytes(boot)
i=0x10
while True:
    k=raw.find(pat,i)
    if k<0: break
    print('boot palette (first 20 bytes of $03E0) found in ROM at f=%06X  bank f%05X-%05X'%(k,(k-0x10)//0x4000,(k-0x10)//0x4000))
    i=k+1
# how many 32-byte windows look like NES palettes (all <=0x3F, >=6 distinct, has 0x0F)
cnt=0; locs=[]
for o in range(0x10,len(raw)-32):
    w=raw[o:o+32]
    if all(x<=0x3F for x in w) and len(set(w))>=6:
        cnt+=1; locs.append(o)
print('32-byte windows that look like NES palette data:',cnt)
# cluster
cl=[]
for o in locs:
    if cl and o-cl[-1][-1]<=48: cl[-1].append(o)
    else: cl.append([o])
print('clusters:',len(cl))
for c in cl[:12]:
    print('  f=%06X..%06X (%d windows)'%(c[0],c[-1]+32,len(c)))
