#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：列出所有 abs/abx/aby/izy/izx 数据引用 + 目标块画像。"""
import sys, pickle, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg


ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
NB = len(prg) // 0x4000
ALL = pickle.load(open('cover.pkl', 'rb'))

BANKS = [int(x) for x in sys.argv[1:]] or sorted(ALL)

def profile(off, n=64):
    bs = raw[off:off+n]
    if not bs:
        return ''
    small = sum(1 for x in bs if x < 0x80)/len(bs)
    uniq = len(set(bs))
    mx = 1; c = 1
    for i in range(1, len(bs)):
        if bs[i] == bs[i-1]:
            c += 1; mx = max(mx, c)
        else:
            c = 1
    return 'small=%.2f uniq=%2d maxrun=%2d' % (small, uniq, mx)

for b in BANKS:
    if b not in ALL:
        continue
    cpu0 = 0xC000 if b == NB-1 else 0x8000
    cv = ALL[b]
    agg = collections.defaultdict(list)
    for k in sorted(cv):
        d = cv[k]
        t = d.get('target'); md = d['mode']
        if t is None or md in ('rel',):
            continue
        if md in ('abx', 'aby', 'izy', 'izx') and cpu0 <= t < cpu0+0x4000:
            agg[t].append((k, d['mnemonic']))
    if not agg:
        continue
    print('=== bank%02d 索引数据引用 %d 个目标 ===' % (b, len(agg)))
    for t in sorted(agg):
        base = 0xC000 if b == NB-1 else 0x8000
        boff = t - base
        fo = 0x10 + b*0x4000 + boff
        sites = agg[t]
        print('  $%04X file 0x%05X x%-3d %-60s %s' % (
            t, fo, len(sites),
            ' | '.join('C:%04X %s' % (k, mn) for k, mn in sites[:4]),
            profile(fo)))
        # 打印前 48 字节
        bs = raw[fo:fo+48]
        print('        %s' % ' '.join('%02X' % x for x in bs))