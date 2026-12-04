import io
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
B17=0x10+17*0x4000   # 0x44010 ; cpu A000-BFFF f0 0x44010
def f(cpu): return B17+(cpu-0x8000)
def dump(a,b):
    for i in range(a,b,16):
        off=f(i)
        print('cpu=%04X f=%06X %s'%(i,off,' '.join('%02X'%x for x in raw[off:off+16])))
print('=== bank17 $9C00-$9D00 ===')
dump(0x9C00,0x9D00)
print('=== bank17 $9A00-$9A40 (record-code validator?) ===')
dump(0x9A00,0x9A40)
print('=== bank17 $9D1A (6 legal codes) ===')
dump(0x9D10,0x9D40)
