#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
同构 bank 巡检（pg36-37-record-domain.md §8 的可复现脚本）

做两件事：
  A) 「指针表 + 24B 记录」形态唯一性扫描：
     对全部 8KB 页 × 全部 256B 对齐窗口，取 (x, x+0x100) 两表合成 16 位序列，
     筛「基本单调（允许 ≤2 次下降）+ 值域 $8000-$C000 + 跨度 >0x1000」的候选，
     再对每个候选输出 lo/hi 两列各自的下降次数——两列都独立有序 ⇒ 假阳性。
  B) 「6 字形号成组」习语巡检：统计各文本 bank 中 `00 01 02 03 04 05` /
     `06 07 08 09 0A 0B` / `24 25 26 27 28 29` 三类 6 连号的落点分布。

纯标准库，直接 `python scan_ptr_tables.py`。
"""
import re

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
d = open(ROM, 'rb').read()
NP = len(d) // 0x2000

print('=== A) 指针表形态扫描（页36/37 模型唯一性）===')
cands = []
for p in range(2, NP):
    base = p * 0x2000 + 0x10
    for x in range(0, 0x1F00, 0x100):
        lo = d[base + x:base + x + 256]
        hi = d[base + x + 0x100:base + x + 0x200]
        v = [lo[i] | (hi[i] << 8) for i in range(256)]
        dec = sum(1 for i in range(1, 256) if v[i] < v[i - 1])
        if dec <= 2 and 0x8000 <= v[0] and v[-1] <= 0xC000 and (v[-1] - v[0]) > 0x1000:
            lo_dec = sum(1 for i in range(1, 256) if lo[i] < lo[i - 1])
            hi_dec = sum(1 for i in range(1, 256) if hi[i] < hi[i - 1])
            cands.append((p, 0x8000 + x, dec, lo_dec, hi_dec, v[0], v[-1]))
for p, cpu, dec, lod, hid, v0, v1 in cands:
    verdict = 'REAL' if lod and hid else 'false-positive'
    print('page %02X tables @$%04X/$%04X  combined dec=%d  lo dec=%d  hi dec=%d  range %04X-%04X  -> %s'
          % (p, cpu, cpu + 0x100, dec, lod, hid, v0, v1, verdict))
print('candidates: %d' % len(cands))

print()
print('=== B) 6 连号字形槽落点 ===')
for pat, name in [(bytes([0, 1, 2, 3, 4, 5]), '劉備關羽張飛(00-05)'),
                  (bytes([6, 7, 8, 9, 10, 11]), 'run2(06-0B)'),
                  (bytes([0x24, 0x25, 0x26, 0x27, 0x28, 0x29]), '葛亮韓..(24-29)')]:
    hits = [m.start() for m in re.finditer(re.escape(pat), d)]
    pages = {}
    for h in hits:
        pages.setdefault(h // 0x2000, []).append(h)
    brief = ', '.join('page%02X:%d' % (k, len(v)) for k, v in sorted(pages.items()))
    print('%-22s hits=%d  %s' % (name, len(hits), brief))

print()
print('=== C) 页0x33 六字组分隔符统计（0x67C0A-0x67D00）===')
base = 0x67C11          # 页0x33 六字组域起点（文件偏移，已按相位校准）
end = base
while end + 7 < len(d) and d[end + 6] in (0x00, 0x10, 0x80, 0x90):
    end += 7
seg = d[base:end]
seps = {}
for i in range(6, len(seg), 7):
    seps[seg[i]] = seps.get(seg[i], 0) + 1
print('groups: %d, bytes: %d, range %06X-%06X' % (len(seg) // 7, len(seg), base, base + len(seg)))
print('separators:', seps)
ids = sorted({b for i in range(0, len(seg), 7) for b in seg[i:i + 6]})
print('glyph ids covered: %d 种, %02X-%02X' % (len(ids), ids[0], ids[-1]))
print('sample groups:', [' '.join('%02X' % b for b in seg[i:i + 6]) for i in range(0, 5 * 7, 7)])