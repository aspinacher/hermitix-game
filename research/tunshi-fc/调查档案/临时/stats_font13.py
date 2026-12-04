# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ = 0x2000
def pg(page, cpu):  # 8KB page mapped at $8000
    return 0x10 + page*PGSZ + (cpu - 0x8000)
def bank16(b, cpu):
    return 0x10 + b*0x4000 + (cpu - 0x8000)

print('=== page54 (0x36) pointer table: lo @ $9E00, hi @ $9F00 ===')
lo = data[pg(54,0x9E00):pg(54,0x9E00)+256]
hi = data[pg(54,0x9F00):pg(54,0x9F00)+256]
ptrs = [lo[i]|hi[i]<<8 for i in range(256)]
print('first 32:', ['%04X'%p for p in ptrs[:32]])
print('last 32 :', ['%04X'%p for p in ptrs[224:]])
def stat(name, b):
    from collections import Counter
    c = Counter(b); n=len(b)
    print('  %-22s n=%5d distinct=%3d zero=%3d%% max=0x%02X' % (name, n, len(c), 100*c.get(0,0)//n, max(b)))
print()
print('=== string records (page54) ===')
for i in [0,1,2,3,4,5,8,16,0x19,0x1A,0x1B,0x20,0x21]:
    p = ptrs[i]
    f = pg(54,p)
    rec = data[f:f+0x20]
    print('  [%3d] ptr $%04X f 0x%X: %s' % (i, p, f, ' '.join('%02X'%x for x in rec)))
print()
print('=== glyph bitmap candidate: page14 (0x0E) CPU $9800 = $39/$3A base ===')
b = data[pg(14,0x9800): pg(14,0x9800)+0x100]
print('  raw   0x1D810:', ' '.join('%02X'%x for x in b[:0x80]))
stat('glyph raw', b)
x = bytes(v^0xFF for v in b)
print('  xorFF 0x1D810:', ' '.join('%02X'%x2 for x2 in x[:0x80]))
stat('glyph xorFF', x)
print()
print('=== bank14 (16KB) whole first 8KB sampling ===')
base = 0x10 + 14*0x4000
seg = data[base:base+0x2000]
# entropy-ish: distinct byte count in 0x200 windows
for o in range(0, 0x2000, 0x400):
    w = seg[o:o+0x400]
    stat('bank14 +0x%04X f0x%X' % (o, base+o), w)
