#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：固定 bank（CPU $C000-$FFFF, 文件 0x9C010-0xA000F）清扫+分支跟踪反汇编，
抽取数据引用（目标在 $C000-$FFFF）。"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
BASE = len(prg)-0x4000      # prg offset of $C000
CPU0 = 0xC000
HI = 0x10000

def o2c(o): return CPU0 + (o-BASE)
def c2o(c): return BASE + (c-CPU0)

# 1) linear sweep seeds
seeds = set()
p = BASE
while p < BASE+0x4000:
    d = R.decode(prg, p, o2c(p))
    if d is None:
        p += 1; continue
    t = d['target']
    if t is not None and d['mnemonic'] in ('JSR','JMP') and CPU0 <= t < HI:
        seeds.add(c2o(t))
    p += d['length']
# add reset/irq/nmi vectors
for va in (0xFFFA,0xFFFC,0xFFFE):
    v = prg[c2o(va)] | (prg[c2o(va)+1]<<8)
    if CPU0 <= v < HI:
        seeds.add(c2o(v))

cover = {}
work = list(seeds)
while work:
    o = work.pop()
    if o < BASE or o >= BASE+0x4000: continue
    if o in cover: continue
    d = R.decode(prg, o, o2c(o))
    if d is None: continue
    cover[o] = d
    nxt = o+d['length']
    mn, md, t = d['mnemonic'], d['mode'], d['target']
    if mn in ('RTS','RTI','BRK'): continue
    if mn == 'JMP':
        if t is not None and CPU0 <= t < HI: work.append(c2o(t))
        continue
    if mn == 'JSR':
        if t is not None and CPU0 <= t < HI: work.append(c2o(t))
        work.append(nxt); continue
    if md == 'rel':
        if t is not None and CPU0 <= t < HI: work.append(c2o(t))
        work.append(nxt); continue
    work.append(nxt)

print('固定 bank 覆盖 %d 条指令, %d 字节' % (len(cover), sum(d['length'] for d in cover.values())))

cnt = collections.Counter(); ex = collections.defaultdict(list)
for o in sorted(cover):
    d = cover[o]; t = d['target']
    if t is None: continue
    if d['mode'] in ('abs','abx','aby','ind') and CPU0 <= t < HI:
        cnt[t] += 1
        if len(ex[t]) < 2: ex[t].append((o2c(o), R.fmt_insn(d)))

print('=== $C000-$FFFF 数据/代码引用 top 60 ===')
for t, c in cnt.most_common(60):
    print(' C:%04X file 0x%05X x%d  %s' % (t, 0x10+c2o(t), c, '; '.join('C:%04X %s'%e for e in ex[t])))

# 输出带标记的反汇编
with open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/fixed-cover.txt','w',encoding='utf-8') as f:
    for o in sorted(cover):
        d = cover[o]
        bs = ' '.join('%02X'%x for x in d['bytes'])
        f.write('C:%04X  file:0x%05X  %-9s %s\n' % (o2c(o), 0x10+o, bs, R.fmt_insn(d)))