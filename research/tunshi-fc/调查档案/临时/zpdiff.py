#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""zpdiff.py — 解析 tasktrace.txt 的 MARK zp 转储, 输出跨帧对照表
用法: python zpdiff.py <tasktrace.txt>
"""
import sys, re

path = sys.argv[1]
marks = []
for line in open(path, encoding='utf-8'):
    m = re.match(r'### MARK f(\d+) zp00-FF: (.*)', line.strip())
    if m:
        frame = int(m.group(1))
        zp = [int(x, 16) for x in m.group(2).split()]
        marks.append((frame, zp))

frames = [f for f, _ in marks]
print('marks at frames:', frames)
print('%-6s %-16s %s' % ('addr', 'frames', 'values'))
for a in range(0x100):
    vals = [zp[a] for _, zp in marks]
    if len(set(vals)) > 1:
        print('$%02X    %-16s %s' % (a, ' '.join('f%-4d' % f for f in frames),
                                     ' '.join('%02X' % v for v in vals)))