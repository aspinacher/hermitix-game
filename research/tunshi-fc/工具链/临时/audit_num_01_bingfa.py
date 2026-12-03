# -*- coding: utf-8 -*-
# audit_num_01: 兵法表回验（角色方案 §4：bank17 $9BA2（60-127）+ $9D32（60-79）共60条）
import sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM=romcfg.resolve_rom('original')
d=open(ROM,'rb').read()
def f8(page, cpu):   # 8KB 页 page 映射 CPU $8000-$9FFF
    return page*0x2000 + (cpu-0x8000) + 0x10
def show(name, off, n):
    b=d[off:off+n]
    print('%s file 0x%X  len %d' % (name, off, n))
    print('  hex :', ' '.join('%02X'%x for x in b))
    print('  dec :', ' '.join('%3d'%x for x in b))
    return b

print('=== A. 兵法表候选1：page17 $9BA2 (brief 口径) ===')
off=f8(0x17,0x9BA2); print('  $9BA2 -> file 0x%X' % off)
show('rng1', off, 0x60)
print('  ---- 继续 0x40 字节（看是否为记录流延续）')
show('rng1+0x60', off+0x60, 0x40)
print('  ---- $9D32  (brief 口径) file 0x%X' % f8(0x17,0x9D32))
show('rng2', f8(0x17,0x9D32), 0x30)
print()
print('=== B. 兵法表候选2：16KB bank17 $9BA2 -> file 0x%X' % (0x10+0x17*0x4000+(0x9BA2-0x8000)))
o2=0x10+0x17*0x4000+(0x9BA2-0x8000)
show('16KB-bank17 $9BA2', o2, 0x40)
print()
print('=== C. 24 阶段×8B 参数块抽样：从 $9BA2 起，按 17B/记录 (1+8+8) 取前 3 条 ===')
for i in range(3):
    p=off+i*17
    b=d[p:p+17]
    print('rec%d @0x%X: ID=%02X name=%s params=%s' % (i,p,b[0],' '.join('%02X'%x for x in b[1:9]),' '.join('%02X'%x for x in b[9:17])))