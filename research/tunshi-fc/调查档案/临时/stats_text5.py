# -*- coding: utf-8 -*-
# U-05 step9: 用已知字形号做"文本特征"扫描，定位剧情文本 bank
import glob, math
from collections import Counter
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
PGSZ = 0x2000
NP = len(data) - 0x10           # PRG 640KB = 80 个 8KB page
npages = NP // PGSZ

KNOWN = {0x10: '请', 0x11: '输', 0x12: '入', 0x13: '你', 0x14: '的', 0x15: '记', 0x16: '录',
         0x17: '码', 0x18: '天', 0x19: '地', 0x1A: '二', 0x1B: '诸', 0x1C: '王', 0x1D: '雨',
         0x1E: '秋', 0x1F: '冬', 0x20: '十', 0x21: '月', 0x22: '年', 0x23: '?', 0x74: '?',
         0x76: '?', 0x7B: '?', 0x84: '酉', 0x85: '醉'}
MARK = {0x14, 0x13, 0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 0x20, 0x21, 0x22}

print('pages=%d  prg=0x%X' % (npages, NP))
rows = []
for p in range(npages):
    off = 0x10 + p*PGSZ
    blk = data[off:off+PGSZ]
    c = Counter(blk)
    mark = sum(c[k] for k in MARK)
    de = c[0x14]                       # 的
    ff = c[0xFF]; zero = c[0x00]
    ent = -sum((v/len(blk)) * math.log2(v/len(blk)) for v in c.values())
    rows.append((p, de, mark, ff, zero, ent, len(c)))
rows.sort(key=lambda r: -r[2])
print('p off       的   标记   FF    00    熵   distinct')
for p, de, mark, ff, zero, ent, d in rows[:40]:
    print('page%2d 0x%05X %5d %5d %5d %5d %5.2f %5d' % (p, 0x10+p*PGSZ, de, mark, ff, zero, ent, d))