#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_glyphsvc.py — 反汇编字体渲染服务 $C000 与 mode0 分派调用点(标题/菜单/战斗 2bpp tileset)"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read(); prg = raw[0x10:]
FIXED_BASE = len(prg) - 0x4000
def off_of(cpu): return FIXED_BASE + (cpu - 0xC000)
def d(cpu, n):
    off = off_of(cpu); cur = cpu; out = []
    for _ in range(n):
        dd = R.decode(prg, off, cur)
        if dd is None: out.append((cur,'.byte $%02X'%prg[off])); off+=1;cur+=1;continue
        out.append((cur,'%-9s %s'%(' '.join('%02X'%x for x in dd['bytes']), R.fmt_insn(dd)))); off+=dd['length'];cur+=dd['length']
    return out
print("=== 字体渲染服务 $C000 起 60 条 ===")
for cpu, txt in d(0xC000, 60): print(" C:%04X  %s" % (cpu, txt))
print("\n=== mode0/其它分派调用点 $DFA0-$E010 ===")
for cpu, txt in d(0xDFA0, 0xC010//1 if False else 0x70): print(" C:%04X  %s" % (cpu, txt))