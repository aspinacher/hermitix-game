#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：对指定 bank 做「清扫+分支跟踪」递归下降反汇编，抽取数据表引用。

用法: python rdis.py BANK [BANK...]
bank 视为映射到 CPU $8000-$BFFF（16KB）。
输出：
  - 覆盖统计
  - 所有 abs/abx/aby/ind 操作数（目标在 $8000-$FFFF）直方图 + 示例指令
  - (zp),Y / (zp,X) 零页指针基址（如果能从紧邻的 LDA #imm 推出）
"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]

def analyze(b):
    base = b*0x4000
    cpu0 = 0x8000
    def off_of(cpu):
        return base + (cpu - cpu0)
    def cpu_of(o):
        return cpu0 + (o - base)

    # 1) 线性清扫找种子
    seeds = set()
    p = 0
    while p < 0x4000:
        d = R.decode(prg, base+p, cpu0+p)
        if d is None:
            p += 1
            continue
        t = d['target']
        if t is not None and d['mnemonic'] in ('JSR','JMP'):
            if 0x8000 <= t <= 0xBFFF:
                seeds.add(off_of(t))
        p += d['length']
    # 2) BFS
    cover = {}
    work = list(seeds)
    while work:
        o = work.pop()
        if o < base or o >= base+0x4000:
            continue
        if o in cover:
            continue
        d = R.decode(prg, o, cpu_of(o))
        if d is None:
            continue
        cover[o] = d
        nxt = o + d['length']
        mn = d['mnemonic']; md = d['mode']; t = d['target']
        if mn in ('RTS','RTI','BRK'):
            continue
        if mn == 'JMP':
            if t is not None and 0x8000 <= t <= 0xBFFF:
                work.append(off_of(t))
            continue
        if mn == 'JSR':
            if t is not None and 0x8000 <= t <= 0xBFFF:
                work.append(off_of(t))
            work.append(nxt)
            continue
        if md == 'rel':
            if t is not None and 0x8000 <= t <= 0xBFFF:
                work.append(off_of(t))
            work.append(nxt)
            continue
        work.append(nxt)
    return cover, base, cpu0

for b in [int(x) for x in sys.argv[1:]]:
    cover, base, cpu0 = analyze(b)
    print('=== bank%d: 覆盖 %d 指令, 代码字节约 %d ===' % (b, len(cover), sum(d['length'] for d in cover.values())))
    cnt = collections.Counter(); ex = collections.defaultdict(list)
    zp_lda = collections.Counter()
    prev = None
    ordered = sorted(cover.items())
    for o, d in ordered:
        t = d['target']
        if t is None:
            prev = d; continue
        if d['mode'] in ('abs','abx','aby','ind') and 0x8000 <= t <= 0xBFFF:
            cnt[t] += 1
            if len(ex[t]) < 2:
                ex[t].append((cpu0+(o-base), R.fmt_insn(d)))
        # (zp),Y with immediate base nearby
        if d['mode'] == 'izy':
            pass
        prev = d
    print('--- $8000-$BFFF 操作数 top 50 ---')
    for t, c in cnt.most_common(50):
        bo = t - 0x8000
        print('   $%04X (bank_off 0x%04X, self file 0x%05X) x%d  %s' % (
            t, bo, 0x10+b*0x4000+bo, c, '; '.join('C:%04X %s' % e for e in ex[t])))
    print()