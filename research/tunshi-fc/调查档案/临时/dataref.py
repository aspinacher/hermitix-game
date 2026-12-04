#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：把候选代码 bank 线性清扫反汇编（映射到 $8000 窗口），抽取所有绝对操作数引用。
用于定位数值表基址。"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]

def sweep(b):
    """线性清扫 bank b（当作 CPU $8000-$BFFF）。返回指令列表 [(cpu, insn)]"""
    base = b*0x4000
    cpu0 = 0x8000
    out = []
    p = 0
    while p < 0x4000:
        d = R.decode(prg, base+p, cpu0+p)
        if d is None:
            p += 1
            continue
        out.append((cpu0+p, d))
        p += d['length']
    return out

for b in (28, 29, 30):
    ins = sweep(b)
    cnt = collections.Counter()
    ex = collections.defaultdict(list)
    selfref = 0
    for cpu, d in ins:
        t = d['target']
        if t is None:
            continue
        if d['mode'] in ('abs','abx','aby','ind') or d['mnemonic']=='JSR':
            if 0x8000 <= t <= 0xBFFF:
                cnt[t] += 1
                if len(ex[t]) < 2:
                    ex[t].append((cpu, R.fmt_insn(d)))
    print('=== bank%d: %d insns, distinct $8000-$BFFF operands=%d ===' % (b, len(ins), len(cnt)))
    for t, c in cnt.most_common(45):
        bo = t - 0x8000
        print('   $%04X (bank_off 0x%04X, self file 0x%05X) x%d  %s' % (
            t, bo, 0x10+b*0x4000+bo, c, '; '.join('C:%04X %s' % e for e in ex[t])))
    print()