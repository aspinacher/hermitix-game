#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_disasm_loop.py — 反汇编 CHR 上传循环 $C600-$C649 及其调用者,追踪 PRG 数据源"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import romtool as R

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
FIXED_BASE = len(prg) - 0x4000

def cpu_to_prgoff(cpu):
    return FIXED_BASE + (cpu - 0xC000)

def disasm_from(cpu, n):
    off = cpu_to_prgoff(cpu)
    cur = cpu
    out = []
    for _ in range(n):
        d = R.decode(prg, off, cur)
        if d is None:
            out.append((cur, off, '.byte $%02X' % prg[off])); off += 1; cur += 1; continue
        bs = ' '.join('%02X' % x for x in d['bytes'])
        out.append((cur, off, '%-9s %s' % (bs, R.fmt_insn(d))))
        off += d['length']; cur += d['length']
    return out

print("=== $C600 起（干净边界）80 条 ===")
for cpu, off, txt in disasm_from(0xC600, 80):
    print(" C:%04X file:0x%05X  %s" % (cpu, off + 0x10, txt))

print("\n=== 调用者 $C5F0 起 40 条（找 JSR $C64F 的上下文）===")
for cpu, off, txt in disasm_from(0xC5F0, 40):
    print(" C:%04X file:0x%05X  %s" % (cpu, off + 0x10, txt))