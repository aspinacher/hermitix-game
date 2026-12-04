#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""hotpc.py — 窗口期 PC 热点直方图（只读）
用法: python hotpc.py --script "..." --from 1900 --to 2400 [--top 40]
输出: 执行次数 top 的 PC（含文件偏移与 bank 上下文）
"""
import argparse, sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--script', default='')
ap.add_argument('--from', dest='fr', type=int, default=0)
ap.add_argument('--to', type=int, default=1000)
ap.add_argument('--top', type=int, default=40)
ap.add_argument('--watch', default='', help='逗号分隔 CPU 地址列表, 命中即打印(带帧/寄存器)')
args = ap.parse_args()

raw = open(args.rom, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script(args.script)

hist = collections.Counter()
watch = [int(x, 16) for x in args.watch.split(',') if x.strip()]
wlog = []

nes.run_frames(args.fr)
frame0 = nes.frame
orig_step = nes.step
def mystep():
    pc = nes.pc
    hist[pc] += 1
    if pc in watch:
        wlog.append('f%-5d pc=%04X A=%02X X=%02X Y=%02X st=%02X $47=%02X $84=%02X $86=%02X $87=%02X' % (
            nes.frame, pc, nes.a, nes.x, nes.y,
            nes.read(0x20 + nes.read(0x32) * 4), nes.read(0x47), nes.read(0x84),
            nes.read(0x86), nes.read(0x87)))
    orig_step()
nes.step = mystep
nes.run_frames(args.to - args.fr)
nes.step = orig_step

print('window f%d..%d, unique PCs=%d, total insns=%d' % (frame0, nes.frame, len(hist), sum(hist.values())))
print('--- top %d PCs ---' % args.top)
for pc, c in hist.most_common(args.top):
    try:
        fo = 0x10 + nes.prg_off(pc)
    except Exception:
        fo = -1
    bank = 'FIX' if pc >= 0xC000 else 'sw r6=%d r7=%d' % (nes.r[6], nes.r[7])
    print('  %04X x%-7d file=0x%05X %s' % (pc, c, fo, bank))
if wlog:
    print('--- watch hits ---')
    for l in wlog[:80]:
        print(l)