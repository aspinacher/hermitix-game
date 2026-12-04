import io, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

p=romcfg.resolve_rom('original')
raw=io.open(p,'rb').read()
def f(off,n): return raw[off:off+n]
# page54 = f 0x6C010..0x6E00F ; page55 = f 0x6E010..0x7000F
P54=0x6C010; P55=0x6E010
print('--- page54 head 128B ---')
d=f(P54,128)
for i in range(0,128,16):
    print('%06X %s'%(P54+i,' '.join('%02X'%b for b in d[i:i+16])))
print('--- page54 0x100..0x140 ---')
d=f(P54+0x100,64)
for i in range(0,64,16):
    print('%06X %s'%(P54+0x100+i,' '.join('%02X'%b for b in d[i:i+16])))
print('--- page55 head 0xE0..0x1A0 ---')
d=f(P55+0xE0,0xC0)
for i in range(0,0xC0,16):
    print('%06X %s'%(P55+0xE0+i,' '.join('%02X'%b for b in d[i:i+16])))
# histogram of byte values in page54
c=collections.Counter(f(P54,0x2000))
print('page54 top bytes:', c.most_common(12))
c2=collections.Counter(f(P55,0x2000))
print('page55 top bytes:', c2.most_common(12))
