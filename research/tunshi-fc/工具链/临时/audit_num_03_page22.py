# -*- coding: utf-8 -*-
# audit_num_03: page 0x22 (十进制34, 16KB bank17 后半) 区域核对：兵法表 + 四段默认数据 + 6 码
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM=romcfg.resolve_rom('original')
d=open(ROM,'rb').read()
def show(name,off,n=48):
    b=d[off:off+n]
    print('%s  file 0x%X len %d' % (name,off,n))
    print('  hex:',' '.join('%02X'%x for x in b))
    return b
print('=== 兵法表 16KB-bank17 $9BA2 -> file 0x%X ===' % (0x44010+(0x9BA2-0x8000)))
show('bingfa rng1', 0x44010+(0x9BA2-0x8000), 0xB0)
print()
print('=== 兵法表 16KB-bank17 $9D32 -> file 0x%X ===' % (0x44010+(0x9D32-0x8000)))
show('bingfa rng2', 0x44010+(0x9D32-0x8000), 0x30)
print()
print('=== 四段默认数据 @ page0x22 ($9Cxx) ===')
segs=[(0x9CA5,7),(0x9CAC,18),(0x9CBE,30),(0x9CDC,30)]
tot=0
for cpu,ln in segs:
    off=0x44000+(cpu-0x8000)+0x10
    print('cpu $%04X len %d -> file 0x%X'%(cpu,ln,off))
    show('  ', off, ln)
    tot+=ln
print('  四段总长',tot,'; $9CA5->$9CEE 跨度', hex(0x9CEE-0x9CA5))
print()
print('=== 与 characters.csv record_hex 比对 ===')
csv=['08 24 2C 31 00 00 12 24 2C 31 00 00 12 24 2C 31 00 00 1C 24 2C 31 54 00 08 24 2C 31 62 00',
     '01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 03 00 01 01 01 01 02 00',
     '06 FF FF FF FF FF FF',
     '02 01 00 02 0D 00 06 29 07 0E 0D 4B 01 14 0E 01 0A 01']
for (cpu,ln),c in zip(segs,csv):
    off=0x44000+(cpu-0x8000)+0x10
    got=' '.join('%02X'%x for x in d[off:off+ln])
    print('cpu $%04X csv:%s'%(cpu,c))
    print('         rom:%s  -> %s'%(got,'MATCH' if got==c else 'MISMATCH'))
print()
print('=== 上下文全景 page0x22 $9B00-$9D80 (0x45B10-0x45D90) ===')
print(' '.join('%02X'%x for x in d[0x45B10:0x45D90]))