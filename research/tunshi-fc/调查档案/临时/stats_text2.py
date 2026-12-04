# -*- coding: utf-8 -*-
# U-05 step2: 修正 page55 基址（$A000 起），重做记录切分
import sys, glob, json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
PGSZ = 0x2000

# page54 = CPU $8000-$9FFF ; page55 = CPU $A000-$BFFF
LO = 0x10 + 54*PGSZ + 0x1E00   # $9E00
HI = 0x10 + 54*PGSZ + 0x1F00   # $9F00
B55 = 0x10 + 55*PGSZ           # $A000
print('LO=0x%05X HI=0x%05X B55=0x%05X' % (LO, HI, B55))

lo = data[LO:LO+256]; hi = data[HI:HI+256]
ptrs = [lo[i] | hi[i] << 8 for i in range(256)]
def f55(cpu): return B55 + (cpu - 0xA000)

print('ptr min=%04X max=%04X' % (min(ptrs), max(ptrs)))
# 单调性
mono = all(ptrs[i] < ptrs[i+1] for i in range(len(ptrs)-1) if ptrs[i] != ptrs[i+1])
print('non-strict monotonic?', mono)

# 重复指针
from collections import Counter
c = Counter(ptrs)
print('dup ptrs:', [(hex(k), v) for k, v in c.items() if v > 1])

# 每项读至 FF（限 0x80）
recs = []
for i, p in enumerate(ptrs):
    f = f55(p)
    if not (B55 <= f < B55 + 0x2000):
        recs.append((i, p, f, -1, b''))
        continue
    j = f
    while j < f + 0x80 and data[j] != 0xFF:
        j += 1
    recs.append((i, p, f, j + 1 - f, data[f:j + 1]))

print()
print('=== 前 20 条 ===')
for i, p, f, ln, b in recs[:20]:
    hdr = ' '.join('%02X' % x for x in b[:0x16])
    body = ' '.join('%02X' % x for x in b[0x16:])
    print('rec[%3d] ptr=$%04X f=0x%05X len=%3d' % (i, p, f, ln))
    print('   hdr+$00..15 : %s' % hdr)
    print('   glyph +$16.. : %s' % body)

# 结构统计
print()
print('=== 头部位统计（用前 130 项，指针递增的部分）===')
n_use = 0
for i, p, f, ln, b in recs:
    if ln <= 0: continue
    n_use += 1
print('有效记录数 =', n_use)
for off in range(0x16):
    cc = Counter()
    for i, p, f, ln, b in recs:
        if ln > 0 and off < ln - 1: cc[b[off]] += 1
    print('+$%02X n=%3d top: %s' % (off, sum(cc.values()),
          ' '.join('%02X:%d' % (k, v) for k, v in cc.most_common(5))))

print()
print('=== glyph 流统计 ===')
gl = Counter(); lens = []
for i, p, f, ln, b in recs:
    if ln <= 0: continue
    g = b[0x16:-1]
    lens.append(len(g))
    for x in g: gl[x] += 1
print('glyph/rec min=%d max=%d' % (min(lens), max(lens)))
print('distinct=%d' % len(gl))
print('ids: ' + ' '.join('%02X' % k for k in sorted(gl)))
json.dump([{'idx': i, 'ptr': p, 'file': f, 'len': ln, 'bytes': list(b)} for i, p, f, ln, b in recs],
          open('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/text_recs54.json', 'w'))