import io, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
LO=0x6DE10   # page54 $9E00
HI=0x6E010   # page54 $9F00
B55=0x6E010  # page55 $A000 -> cpu A000
def f55(cpu): return B55+(cpu-0xA000)
ptr=[]
for i in range(256):
    l=raw[LO+i]; h=raw[HI+i]; ptr.append((h<<8)|l)
print('ptr min=%04X max=%04X'%(min(ptr),max(ptr)))
c=collections.Counter(ptr)
print('distinct',len(c),'top',c.most_common(5))
# dump first 40 records
for i in range(40):
    p=ptr[i]
    if p<0xA000: print('%3d ptr=%04X (out of page55)'%(i,p)); continue
    d=raw[f55(p):f55(p)+32]
    print('%3d f=%06X ptr=%04X %s'%(i,f55(p),p,' '.join('%02X'%b for b in d)))
