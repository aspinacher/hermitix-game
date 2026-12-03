# -*- coding: utf-8 -*-
# audit_num_02: 兵法表(brief口径 bank17=十进制17, PRG 0x22000) + 6组合法码 + 四段默认数据
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM=romcfg.resolve_rom('original')
d=open(ROM,'rb').read()
def f(page,cpu): return page*0x2000 + (cpu-0x8000) + 0x10
def show(name,off,n=48):
    b=d[off:off+n]
    print('%s  file 0x%X len %d' % (name,off,n))
    print('  hex:',' '.join('%02X'%x for x in b))
    print('  dec:',' '.join('%3d'%x for x in b))
    return b

print('=== 1. 兵法表 range1：cpu $9BA2 -> file', hex(f(17,0x9BA2)))
b1=show('rng1', f(17,0x9BA2), 0xC0)
print('=== 1b. 兵法表 range2：cpu $9D32 -> file', hex(f(17,0x9D32)))
b2=show('rng2', f(17,0x9D32), 0x40)
print('=== 1c. $9BA2 .. $9D32 间距 =', hex(0x9D32-0x9BA2), '字节')
print()
print('=== 2. 6 组合法码：bank 0x22(十进制34) cpu $9D2A -> file', hex(f(0x22,0x9D2A)))
show('codes', f(0x22,0x9D2A), 24)
exp=[0x14,0x42,0x46,0x0A, 0x1A,0x13,0x3C,0x10, 0x88,0x98,0xAA,0xBD,
     0x4D,0x9E,0xAA,0xA9, 0x50,0x8D,0x40,0x65, 0xEE,0x80,0x65,0xA9]
got=list(d[f(0x22,0x9D2A):f(0x22,0x9D2A)+24])
print('  expected:',' '.join('%02X'%x for x in exp))
print('  MATCH' if got==exp else '  MISMATCH', )
if got!=exp:
    for i,(a,b) in enumerate(zip(exp,got)):
        if a!=b: print('   diff idx %d exp %02X got %02X'%(i,a,b))
print()
print('=== 3. 四段默认数据源（cpu $9Cxx, page17）')
for cpu,ln in [(0x9CA5,7),(0x9CAC,18),(0x9CBE,30),(0x9CDC,30)]:
    show('src cpu $%04X'%cpu, f(17,cpu), ln)
print('  ---- 区域全景 0x23C00-0x23D80')
print('  hex:',' '.join('%02X'%x for x in d[0x23C00:0x23D80]))