#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描：1) BCD 密度块扫描  2) 定长记录（常数列/等差列）结构扫描"""
import sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
def isbcd(b): return (b>>4) <= 9 and (b & 0x0F) <= 9

# ---- 1. BCD density per 512B block ----
blk = 512
print('=== BCD density top blocks (>=0.45) ===')
res=[]
for o in range(0, N, blk):
    s = prg[o:o+blk]
    c = sum(1 for x in s if isbcd(x))
    r = c/len(s)
    res.append((o, r))
hi = [(o,r) for o,r in res if r >= 0.45]
# merge contiguous
merged=[]
for o,r in hi:
    if merged and merged[-1][1] == o-blk:
        merged[-1][1] = o+blk
    else:
        merged.append([o, o+blk, r])
for a,b,r in merged:
    print('  file 0x%05X-0x%05X  bank %d-%d  bcd %.3f  (example bytes %s)' % (
        0x10+a, 0x10+b-1, (0x10+a-0x10)//0x4000, (0x10+b-1)//0x4000, r,
        ' '.join('%02X'%x for x in prg[a:a+32])))