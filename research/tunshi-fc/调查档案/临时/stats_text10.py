import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
LO=0x6DE10  # page36 $9E00  (lo bytes)
HI=0x6DF10  # page36 $9F00  (hi bytes)
B37=0x6E010 # page37 $A000
def f37(cpu): return B37+(cpu-0xA000)
ptr=[(raw[HI+i]<<8)|raw[LO+i] for i in range(256)]
print('ptr range %04X-%04X distinct=%d'%(min(ptr),max(ptr),len(set(ptr))))
c=collections.Counter(ptr); print('top dup:',c.most_common(4))
# gaps
gaps=[ptr[i+1]-ptr[i] for i in range(255)]
print('gap min=%d max=%d'%(min(gaps),max(gaps)))
print('gaps hist:',collections.Counter(gaps).most_common(12))
for i in list(range(40)):
    p=ptr[i]
    assert 0xA000<=p<=0xBFFF, (i,hex(p))
    d=raw[f37(p):f37(p)+32]
    print('%3d f=%06X cpu=%04X %s'%(i,f37(p),p,' '.join('%02X'%b for b in d)))
