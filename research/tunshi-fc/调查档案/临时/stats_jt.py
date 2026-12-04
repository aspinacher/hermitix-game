import io,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
# find 8..16 consecutive u16 LE pointers, all in [$8000,$BFFF], pointing into the SAME bank as the table
found=[]
for off in range(0x10,len(raw)-32,1):
    b=(off-0x10)//0x4000
    lo=0x8000+(0x10+b*0x4000-0x10-b*0x4000)  # unused
    vals=[raw[off+2*i]|(raw[off+2*i+1]<<8) for i in range(10)]
    if not all(0x8000<=v<=0xBFFF for v in vals): continue
    tb=(off-0x10)//0x4000
    if all((v-0x8000)//0x4000==tb for v in vals):
        # monotonic-ish, distinct
        if len(set(vals))>=8 and vals!=sorted(vals):
            found.append((off,vals))
print('candidate within-bank jump tables (10 entries):',len(found))
for off,vals in found[:20]:
    tb=(off-0x10)//0x4000
    print('table f=%06X bank=%d cpu=%04X -> %s'%(off,tb,0x8000+((off-0x10)%0x4000),' '.join('%04X'%v for v in vals)))
