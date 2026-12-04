#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：给定 (bank, cpu_addr)，打印该地址周边代码上下文 + 目标数据 dump。

用法: python ctx.py BANK CPUADDR [BEFORE] [AFTER]     # 例: ctx.py 30 B5F6 12 24
      python ctx.py --run                        # 跑全 bank 递归下降并缓存到 cover.json
"""
import sys, os, json, pickle
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
NB = len(prg) // 0x4000
CACHE = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'cover.pkl')

def analyze(b, cpu0):
    base = b*0x4000
    def off_of(t): return base + (t - cpu0)
    def cpu_of(o): return cpu0 + (o - base)
    seeds = set()
    p = 0
    while p < 0x4000:
        d = R.decode(prg, base+p, cpu0+p)
        if d is None:
            p += 1; continue
        t = d.get('target')
        if t is not None and d['mnemonic'] in ('JSR','JMP') and cpu0 <= t < cpu0+0x4000:
            seeds.add(off_of(t))
        p += d['length']
    cover = {}
    work = list(seeds)
    while work:
        o = work.pop()
        if o < base or o >= base+0x4000 or o in cover: continue
        d = R.decode(prg, o, cpu_of(o))
        if d is None: continue
        cover[o] = d
        nxt = o + d['length']
        mn = d['mnemonic']; md = d['mode']; t = d.get('target')
        if mn in ('RTS','RTI','BRK'): continue
        if mn == 'JMP':
            if t is not None and cpu0 <= t < cpu0+0x4000: work.append(off_of(t))
            continue
        if mn == 'JSR':
            if t is not None and cpu0 <= t < cpu0+0x4000: work.append(off_of(t))
            work.append(nxt); continue
        if md == 'rel':
            if t is not None and cpu0 <= t < cpu0+0x4000: work.append(off_of(t))
            work.append(nxt); continue
        work.append(nxt)
    return {cpu0+(o-base): d for o, d in cover.items()}, base, cpu0

ALL = {}
if os.path.exists(CACHE):
    ALL = pickle.load(open(CACHE, 'rb'))
else:
    for b in range(NB):
        cv, base, cpu0 = analyze(b, 0xC000 if b == NB-1 else 0x8000)
        if len(cv) >= 30:
            ALL[b] = cv
    pickle.dump(ALL, open(CACHE, 'wb'))

def run_all():
    for b in sorted(ALL):
        print('bank%02d: %d insn' % (b, len(ALL[b])))

def ctx(b, addr, before=10, after=20):
    cv = ALL[b]
    base = 0xC000 if b == NB-1 else 0x8000
    # 找到覆盖点
    ks = sorted(cv)
    # 二分定位
    import bisect
    i = bisect.bisect_right(ks, addr) - 1
    lo = max(0, i-before)
    print('--- bank%02d context around $%04X (file 0x%05X) ---' % (b, addr, 0x10+b*0x4000+(addr-base)))
    for k in ks[lo:i+after+1]:
        d = cv[k]
        fo = 0x10+b*0x4000+(k-base)
        by = ' '.join('%02X' % x for x in prg[0x10-b0 if False else (b*0x4000+(k-base)):(b*0x4000+(k-base))+d['length']])
        mark = ' >>' if k == addr else '   '
        print('%s C:%04X file:0x%05X %-11s %-10s %-4s %s' % (
            mark, k, fo, by, d['mnemonic'], d['mode'],
            ('$%04X' % d['target']) if d.get('target') is not None else ''))
    print()

def dump(off, n=192, w=16, tag=''):
    print('--- data dump file 0x%05X %s ---' % (off, tag))
    bs = raw[off:off+n]
    for i in range(0, len(bs), w):
        print(' %05X  %s' % (off+i, ' '.join('%02X' % x for x in bs[i:i+w])))
    print()

if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == '--run':
        run_all()
    elif len(sys.argv) >= 3:
        b = int(sys.argv[1]); a = int(sys.argv[2], 16)
        be = int(sys.argv[3]) if len(sys.argv) > 3 else 10
        af = int(sys.argv[4]) if len(sys.argv) > 4 else 24
        ctx(b, a, be, af)
        for extra in sys.argv[5:]:
            dump(int(extra, 16), 192)