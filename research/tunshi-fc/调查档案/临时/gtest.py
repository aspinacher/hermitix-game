import io
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
FONT=0x1D810
def rows(g,order):
    b=raw[FONT+g*32:FONT+g*32+32]
    T=[b[0:8],b[8:16],b[16:24],b[24:32]]
    if order=='TLBLTRBR': TL,BL,TR,BR=T
    else: TL,TR,BL,BR=T
    out=[]
    for r in range(16):
        l=(TL if r<8 else BL)[r%8]; rt=(TR if r<8 else BR)[r%8]
        out.append(''.join('#' if (l>>c)&1 else '.' for c in range(7,-1,-1))+
                   ''.join('#' if (rt>>c)&1 else '.' for c in range(7,-1,-1)))
    return out
for g in (0x10,0x12,0x14,0x16,0x17,0x18,0x32):
    print('=== g%02X order=TL,BL,TR,BR'%g)
    for r in rows(g,'TLBLTRBR'): print(r)
    print('=== g%02X order=TL,TR,BL,BR'%g)
    for r in rows(g,'TLTRBLBR'): print(r)
