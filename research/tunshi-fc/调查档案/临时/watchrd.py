#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""watchrd.py — 监视指定内存地址的读取者（只读）
用法: python watchrd.py --script "..." --from 2000 --to 2400 --reads "6094-60A0"
"""
import argparse, sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--script', default='')
ap.add_argument('--from', dest='fr', type=int, default=0)
ap.add_argument('--to', type=int, required=True)
ap.add_argument('--reads', required=True, help='形如 6094-60A0')
ap.add_argument('--top', type=int, default=40)
args = ap.parse_args()

lo, hi = args.reads.split('-')
lo, hi = int(lo, 16), int(hi, 16)

raw = open(args.rom, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script(args.script)
nes.run_frames(args.fr)

hist = collections.Counter()
vals = collections.Counter()
orig_read = nes.read
def myread(a):
    v = orig_read(a)
    if lo <= (a & 0xFFFF) <= hi and nes.frame >= args.fr:
        hist[nes.pc] += 1
        vals[(a & 0xFFFF, v)] += 1
    return v
nes.read = myread
orig_step = nes.step
# read 打点要在 step 内(读指令时 pc 已前移) —— 用 step 包装记录读前 pc
def mystep():
    orig_step()
nes.step = mystep
nes.run_frames(args.to - args.fr)

prg = raw[0x10:]
print('reads of $%04X-$%04X in f%d..f%d:' % (lo, hi, args.fr, args.to))
print('--- reader PC top ---')
for pc, c in hist.most_common(args.top):
    try:
        fo = 0x10 + nes.prg_off(pc)
    except Exception:
        fo = -1
    d = R.decode(prg, fo - 0x10, pc) if 0 <= fo - 0x10 < len(prg) else None
    ins = R.fmt_insn(d) if d else '?'
    print('  pc=%04X x%-6d file=0x%05X %s' % (pc, c, fo, ins))
print('--- (addr,val) pairs ---')
for (a, v), c in vals.most_common(30):
    print('  $%04X=%02X x%d' % (a, v, c))