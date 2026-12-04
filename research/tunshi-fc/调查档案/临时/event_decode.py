#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""event_decode.py — 解出 bank 0x34 的事件记录池
实证: $DA06 LDA $6500,Y(标记) / $DA0B $8800,Y(ptr lo) / $DA10 $8840,Y(ptr hi)
      $DA17-DA25 顺序三元组 (0C, 0D, 0E) 比对
输出: 数据表/maps/event-records.csv
"""
import csv, os

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps'
PRG = open(ROM, 'rb').read()[0x10:]
B = 0x34 * 0x2000

tags = [PRG[B + (0x6500 - 0x8000) + i] for i in range(256)]
plo = [PRG[B + (0x8800 - 0x8000) + i] for i in range(256)]
phi = [PRG[B + (0x8840 - 0x8000) + i] for i in range(256)]
ptrs = [(phi[i] << 8) | plo[i] for i in range(256)]

TERM = 0x00
rows = []
for i, p in enumerate(ptrs):
    o = B + (p - 0x8000)
    # 记录至遇到 0x00 或下一入口/池尾; 取 32 字节窗口
    rec = list(PRG[o:o + 32])
    # 切分三元组流
    trips = []
    j = 0
    while j + 2 < len(rec) and len(trips) < 8:
        c, d, e = rec[j], rec[j + 1], rec[j + 2]
        trips.append((c, d, e))
        j += 3
    rows.append((i, tags[i], p, o, rec))

with open(os.path.join(OUT, 'event-records.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['event_idx_1F', 'tag_from_6500', 'ptr_cpu', 'prg_offset',
                'first_triple_C_D_E', 'record_bytes_32', 'evidence'])
    for i, tag, p, o, rec in rows:
        t = rec[:3]
        w.writerow([i, tag, p, o,
                    '%02X %02X %02X' % tuple(t),
                    ' '.join('%02X' % x for x in rec),
                    '$DA06 tag $F2; $DA0B/DA10 lo/hi; $DA17-25 compare C/D/E'])

# 共享池分析
from collections import Counter
c = Counter(ptrs)
print('256 项 → 不同指针 %d 个；被共享最多的: %s' % (len(c), [(hex(k), v) for k, v in c.most_common(5)]))
print('tag 值分布:', Counter(tags).most_common(10))
# 检查记录池起点是否真的是 $8880
base = B + (0x8880 - 0x8000)
print('pool base $8880:', ' '.join('%02X' % x for x in PRG[base:base + 16]))
print('rows:', len(rows))