#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_callers.py — 反汇编分派器 $C5B2/$C5C4 前因后果 + 全 PRG 搜索关键例程调用者"""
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
    off = cpu_to_prgoff(cpu); cur = cpu; out = []
    for _ in range(n):
        d = R.decode(prg, off, cur)
        if d is None:
            out.append((cur, off, '.byte $%02X' % prg[off])); off += 1; cur += 1; continue
        bs = ' '.join('%02X' % x for x in d['bytes'])
        out.append((cur, off, '%-9s %s' % (bs, R.fmt_insn(d))))
        off += d['length']; cur += d['length']
    return out

print("=== 分派器 $C580(单字形) + $C5B2/$C5C4 起 $C601 区域 ===")
for cpu, off, txt in disasm_from(0xC580, 0xC601 - 0xC580 + 60):
    print(" C:%04X file:0x%05X  %s" % (cpu, off + 0x10, txt))

# ---- 搜索关键例程调用者 ----
key = {
    0xC5B2:'dispatch-C5B2', 0xC5C4:'dispatch-C5C4',
    0xC580:'oneglyph-C580', 0xC5FE:'mode0-C5FE', 0xC60C:'mode4-C60C',
    0xC000:'rendsvc-C000', 0xC66F:'OAM-builder-C66F',
}
print("\n=== 全 PRG 搜索 JSR → 关键例程 ===")
for off in range(len(prg) - 2):
    if prg[off] == 0x20:
        t = (prg[off+2] << 8) | prg[off+1]
        if t in key:
            here = ''
            if FIXED_BASE <= off < FIXED_BASE + 0x4000:
                here = 'C:%04X' % (0xC000 + (off - FIXED_BASE))
            # 若在切换窗口, 尝试算 bank+off
            elif off < len(prg):
                bank = off // 0x4000
                here = 'bank%d file:0x%05X' % (bank, off + 0x10)
            print(" 文件0x%05X JSR $%04X <- %s  [%s]" % (off + 0x10, t, key[t], here))