#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_disasm_c643.py — 从精确边界 $C643 线性反汇编 CHR 上传例程 + 全 PRG 引用搜索"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import romtool as R

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]                 # PRG 数据（romtool main 用法）
FIXED_BASE = len(prg) - 0x4000   # bank39 文件内偏移(相对 prg)
# CPU $Cxxx → prg 内偏移
def cpu_to_prgoff(cpu):
    return FIXED_BASE + (cpu - 0xC000)

def disasm_from(cpu, n):
    off = cpu_to_prgoff(cpu)
    lines = []
    cur = cpu
    for _ in range(n):
        d = R.decode(prg, off, cur)
        if d is None:
            lines.append((cur, off, '.byte $%02X' % prg[off], None))
            off += 1; cur += 1
            continue
        bs = ' '.join('%02X' % x for x in d['bytes'])
        lines.append((cur, off, '%-8s %s' % (bs, R.fmt_insn(d)), d))
        off += d['length']; cur += d['length']
    return lines

print("=== 反汇编 $C643 起（120 条）===")
for cpu, off, txt, d in disasm_from(0xC643, 120):
    print(" C:%04X file:0x%05X  %s" % (cpu, off + 0x10, txt))

# ---- 全 PRG 搜索引用 C643 / C640 / C648 的 JSR(op=0x20)/JMP(op=0x4C) ----
print("\n=== 全 PRG 搜索 JSR/JMP → $C640/$C643/$C640-$C65F 区 ===")
targets = set(range(0xC640, 0xC660))
for off in range(len(prg) - 2):
    op = prg[off]
    if op in (0x20, 0x4C):  # JSR abs, JMP abs
        t = (prg[off+2] << 8) | prg[off+1]
        if t in targets:
            cpu_here = None
            # 计算这条指令在固定 bank 的 cpu(仅当在 bank39)
            if FIXED_BASE <= off < FIXED_BASE + 0x4000:
                cpu_here = 0xC000 + (off - FIXED_BASE)
            mnem = 'JSR' if op == 0x20 else 'JMP'
            print(" 文件0x%05X %s $%04X %s" % (
                off + 0x10, mnem, t,
                ('(bank39 C:%04X)' % cpu_here) if cpu_here else ''))