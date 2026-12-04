#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：全 PRG 递归下降反汇编 + 数据表引用普查。

对每个 16KB bank：
  - 线性清扫取 JSR/JMP 目标作种子，BFS 递归下降
  - 收集所有含操作数的指令：abs / abx / aby / izy / izx / imm
  - 目标落在 PRG 内（$8000-$FFFF 镜像）者，按 (bank, bank_off, mode) 聚合
输出 CSV-ish 排行 + 每个 bank 简要统计。
"""
import sys, collections, json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
NB = len(prg) // 0x4000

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
    return cover, base, cpu0

ALL = {}
for b in range(NB):
    cover, base, cpu0 = analyze(b, 0xC000 if b == NB-1 else 0x8000)
    if len(cover) < 30:
        continue
    ALL[b] = (cover, base, cpu0)
    print('bank%02d: %d insn, %d bytes' % (b, len(cover), sum(d['length'] for d in cover.values())))

# 数据引用聚合
agg = collections.defaultdict(lambda: [0, [], ''])
for b,(cover, base, cpu0) in sorted(ALL.items()):
    for o, d in sorted(cover.items()):
        t = d.get('target')
        md = d['mode']
        if t is None or md in ('rel',): continue
        if md in ('abs','abx','aby','izy','izx') and cpu0 <= t < cpu0+0x4000:
            key = (b, t-cpu0, md)
            agg[key][0] += 1
            if len(agg[key][1]) < 4:
                agg[key][1].append('C:%04X %s' % (cpu0+(o-base), R.fmt_insn(d)))

print()
print('=== 数据引用 top 120 (同 bank 内 $8000/$C000 段目标) ===')
rank = sorted(agg.items(), key=lambda kv: -kv[1][0])
for (b, bo, md), (c, ex, _) in rank[:120]:
    print('  bank%02d boff 0x%04X file 0x%05X %-4s x%-3d  %s' % (b, bo, 0x10+b*0x4000+bo, md, c, ' | '.join(ex)))