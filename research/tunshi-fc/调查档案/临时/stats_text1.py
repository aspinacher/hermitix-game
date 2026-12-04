# -*- coding: utf-8 -*-
# U-05 step1: 复核 page54/55 记录结构与 $C000 渲染例程
import sys, glob, json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
assert len(data) == 655376
prg = data[0x10:]
PGSZ = 0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
BASE39 = 0x10 + 39*0x4000

def dis(cpu_start, cpu_end):
    out = []
    a = cpu_start
    while a < cpu_end:
        d = R.decode(prg, 39*0x4000 + (a-0xC000), a)
        if d is None:
            out.append('%04X: ??' % a); a += 1; continue
        out.append(R.fmt_insn(d))
        a += d['length']
    return out

print('=== bank39 $C000-$C0B0 (render_glyphs) ===')
for l in dis(0xC000, 0xC0B0): print(l)

lo = data[pg(54,0x9E00):pg(54,0x9E00)+256]
hi = data[pg(54,0x9F00):pg(54,0x9F00)+256]
ptrs = [lo[i]|hi[i]<<8 for i in range(256)]
print()
print('=== 256 pointers (page54/55) ===')
print(' '.join('%04X'%p for p in ptrs))
print('min=%04X max=%04X' % (min(ptrs), max(ptrs)))

# 记录切分：每项读到 FF 或 !=FF 超过 0x60
recs = []
for i,p in enumerate(ptrs):
    f = pg(55,p)
    j = f
    while j < f+0x80 and data[j] != 0xFF:
        j += 1
    recs.append((i, p, f, j+1, data[f:j+1]))

print()
print('=== 前 12 条原始记录 ===')
for i,p,f,ln,b in recs[:12]:
    print('rec[%3d] ptr=$%04X f=0x%05X len=%d : %s' % (i,p,f,ln,' '.join('%02X'%x for x in b)))

# header 逐字节分布
print()
print('=== 头部位统计 (+$00..+$15) ===')
from collections import Counter
for off in range(0x16):
    c = Counter()
    for i,p,f,ln,b in recs:
        if off < len(b)-1: c[b[off]] += 1
    top = c.most_common(6)
    print('+$%02X : n=%3d top=%s' % (off, sum(c.values()), ' '.join('%02X:%d'%(k,v) for k,v in top)))

# glyph stream 统计 (+$16..)
print()
print('=== glyph 流统计 (+$16 起, 至 FF 前) ===')
allg = Counter(); lens = []
for i,p,f,ln,b in recs:
    g = b[0x16:len(b)-1]
    lens.append(len(g))
    for x in g: allg[x] += 1
print('glyph count per rec: min=%d max=%d' % (min(lens), max(lens)))
print('distinct glyph ids=%d' % len(allg))
print('top40: ' + ' '.join('%02X:%d'%(k,v) for k,v in allg.most_common(40)))
print('sorted ids: ' + ' '.join('%02X'%k for k in sorted(allg)))
json.dump([{'idx':i,'ptr':p,'file':f,'len':ln,'bytes':list(b)} for i,p,f,ln,b in recs],
          open('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/text_recs54.json','w'))