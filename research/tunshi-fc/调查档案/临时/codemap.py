#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：全 PRG 线性清扫反汇编，找代码区并抽取数据表引用。
种子贪心扫描：从 offset 起连续解出 >= NEED 条合法指令（遇非法字节即止）→ 视为代码种子。
随后累积覆盖掩码，输出：
  - 代码区间清单
  - 代码区内所有绝对操作数（目标在 $8000-$FFFF）直方图（含 abs/abx/aby/(zp),Y 基址）"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
NEED = 20

cover = bytearray(N)
seeds = []
o = 0
while o < N:
    if cover[o]:
        o += 1
        continue
    # greedy sweep
    p = o
    cnt = 0
    last_end = o
    while p < N:
        d = R.decode(prg, p, 0x8000 + (p % 0x4000) + 0x4000 * 0)  # cpu addr irrelevant except rel
        if d is None:
            break
        p += d['length']
        cnt += 1
        last_end = p
    if cnt >= NEED:
        seeds.append((o, last_end))
        for i in range(o, last_end):
            cover[i] = 1
        o = last_end
    else:
        o += 1

# 合并相邻/相近代码区
merged = []
for a, b in seeds:
    if merged and a - merged[-1][1] <= 16:
        merged[-1][1] = b
    else:
        merged.append([a, b])

print('=== 代码区间（合并间隙<=16B）共 %d 段 ===' % len(merged))
tot = 0
for a, b in merged:
    tot += b - a
    print(' file 0x%05X-0x%05X bank%02d boff 0x%04X-0x%04X  len=%d' % (
        0x10+a, 0x10+b-1, a//0x4000, a%0x4000, (b-1)%0x4000, b-a))
print('总代码字节 %d / %d = %.1f%%' % (tot, N, 100.0*tot/N))