#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""tracepath.py — 按键后的代码路径追踪（只读, v2）
与基线(不按键)运行做差集, 精确输出按键引发的代码路径; 文件偏移按执行时 bank 状态记录。
用法: python tracepath.py --press "2000:1:15" --runto 2015 [--startframe 2000]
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
ap.add_argument('--pre', default='90:8:5,1200:8:5,1900:1:40')
ap.add_argument('--press', required=True)
ap.add_argument('--runto', type=int, required=True)
ap.add_argument('--startframe', type=int, default=None)
ap.add_argument('--full', action='store_true', help='不做差集, 输出全部(去重保序)')
args = ap.parse_args()

raw = open(args.rom, 'rb').read()
prg = raw[0x10:]

def run(script, start):
    nes = NES(raw, trace=False)
    nes.btn_script = parse_script(script)
    trace = []
    orig_step = nes.step
    def mystep():
        if nes.frame >= start:
            try:
                fo = nes.prg_off(nes.pc)
            except Exception:
                fo = -1
            trace.append((nes.pc, fo, nes.r[6], nes.r[7]))
        orig_step()
    nes.step = mystep
    nes.run_frames(args.runto)
    return trace

press_frame = int(args.press.split(':')[0])
start = args.startframe if args.startframe is not None else press_frame
base = run(args.pre, start)
main = run(args.pre + ',' + args.press, start)
base_pcs = set(pc for pc, _, _, _ in base)

seen = []
cnt = collections.Counter(pc for pc, _, _, _ in main)
for pc, fo, r6, r7 in main:
    if pc in seen:
        continue
    if not args.full and pc in base_pcs:
        continue
    seen.append((pc, fo, r6, r7))

print('press@f%d, main trace insns=%d unique=%d, baseline unique=%d, diff=%d' % (
    press_frame, len(main), len(cnt), len(base_pcs), len(seen)))
print('--- 按键引发路径(去重保序, 按执行时文件偏移) ---')
for pc, fo, r6, r7 in seen:
    d = R.decode(prg, fo - 0x10, pc) if 0 <= fo - 0x10 < len(prg) else None
    ins = R.fmt_insn(d) if d else '?'
    print('  %04X x%-6d file=0x%05X r6=%d r7=%d  %s' % (pc, cnt[pc], fo, r6, r7, ins))