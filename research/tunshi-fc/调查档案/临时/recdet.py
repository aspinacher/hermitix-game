#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：定长记录表探测（RPG 数值表专用）。
判据：对 stride L in {6,8,10,12,16}，在窗口内取 N 条记录，
      要求每个字节列 small(<100) 占比 >= 0.90，且 u16 首列 >= 0.85 落在 [1,9999]，
      且记录间不全是常量（至少 40% 行首列不同）。
输出高置信候选。"""
import sys, collections

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
NB = N // 0x4000

BANKS = [int(x) for x in sys.argv[1:]] or [17,20,26,28,29,30,39]
STRIDES = [6,8,10,12,16]
MINREC = 20

def detect(lo, hi):
    out = []
    for L in STRIDES:
        for start in range(lo, hi):
            m = (hi - start) // L
            if m < MINREC:
                break
            # 逐列统计
            ok = True
            smallcnt = [0]*L
            firstvals = []
            for r in range(m):
                base = start + r*L
                rec = prg[base:base+L]
                if len(rec) < L:
                    break
                for k in range(L):
                    if rec[k] < 100:
                        smallcnt[k] += 1
                firstvals.append(rec[0] | (rec[1] << 8))
            frac = [c/m for c in smallcnt]
            if min(frac) < 0.90:
                continue
            good = sum(1 for v in firstvals if 1 <= v <= 9999)
            if good/m < 0.85:
                continue
            u = len(set(firstvals))
            if u/m < 0.40:
                continue
            out.append((m, L, start))
    return out

for b in BANKS:
    lo = b*0x4000
    hi = lo + 0x4000
    res = detect(lo, hi)
    if not res:
        print('bank%02d: 无候选' % b)
        continue
    # 合并相邻 start
    res.sort(key=lambda x: (-x[0], x[1]))
    print('=== bank%02d ===' % b)
    seen = []
    for m, L, start in res:
        if any(abs(start - s) < L*2 and L == l for _, l, s in seen):
            continue
        seen.append((m, L, start))
        fo = 0x10 + start
        print('  start file 0x%05X (cpu $%04X) stride=%2d records=%d' % (
            fo, 0x8000+(start % 0x4000), L, m))
    if len(seen) > 40:
        print('  ... 共 %d 个候选（已显示 40）' % len(seen))