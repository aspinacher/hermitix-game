#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_nav.py — 跑帧导航：报告 task/sub 状态时间线 + 每帧 NT/CHR 写 PC，用于找到「野外地图装载」时刻。
用法: python map_nav.py --frames 1200 --script "60:8:6" [--outfile ...]
"""
import argparse, os, sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--frames', type=int, default=1200)
ap.add_argument('--script', default='')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_nav.txt')
ap.add_argument('--fixed', default='A', choices=['A', 'B'])
args = ap.parse_args()

raw = open(args.rom, 'rb').read()
nes = NES(raw, fixed_mode=args.fixed, trace=True)
nes.btn_script = parse_script(args.script)

per_frame = collections.defaultdict(lambda: [0, 0, collections.Counter(), collections.Counter()])
tl = []

orig_ppu = nes.ppu_write
def my_ppu(addr, val):
    if addr & 7 == 7:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            per_frame[nes.frame][0] += 1
            per_frame[nes.frame][2][nes.pc] += 1
        elif a < 0x3F00:
            per_frame[nes.frame][1] += 1
            per_frame[nes.frame][3][nes.pc] += 1
    orig_ppu(addr, val)
nes.ppu_write = my_ppu

prev = None
def cb(n):
    global prev
    key = (n.ram[0x32], n.ram[0x33], n.ctrl, n.mask, tuple(n.r[6:8]))
    if key != prev:
        tl.append('f%-5d task=%02X sub=%02X ctrl=%02X mask=%02X reg6=%02X reg7=%02X|chrW=%d ntW=%d' % (
            n.frame, n.ram[0x32], n.ram[0x33], n.ctrl, n.mask, n.r[6], n.r[7],
            per_frame[n.frame][0], per_frame[n.frame][1]))
        prev = key

ok = nes.run_frames(args.frames, on_frame=cb)
lines = ['halist=%s reason=%s frames=%d' % (ok, nes.halt_reason or '-', nes.frame)]
lines += tl
lines.append('--- 每帧写统计(仅写>0 帧) ---')
for f in sorted(per_frame):
    c, n, cpcs, npcs = per_frame[f]
    if c or n:
        lines.append('f%-5d chrW=%-5d ntW=%-5d chrPC=%s ntPC=%s' % (
            f, c, n, ','.join('%04X:%d' % x for x in cpcs.most_common(3)),
            ','.join('%04X:%d' % x for x in npcs.most_common(3))))
out = '\n'.join(lines)
if args.out:
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    open(args.out, 'w', encoding='utf-8').write(out)
print(out[:4000])
print('[ok] ->', args.out)