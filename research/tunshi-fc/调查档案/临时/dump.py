#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""dump.py — 指定帧的内存快照（只读）
用法: python dump.py --script "..." --at 2000 --addrs "0000-00FF,6000-60FF" [--wram]
区域按零页/RAM($0000-$1FFF)/sram5($5000-$5FFF)/wram($6000-$7FFF)/vram 自动选源
"""
import argparse, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--script', default='')
ap.add_argument('--at', type=int, required=True)
ap.add_argument('--addrs', required=True, help='逗号分隔, 如 0000-00FF,6000-60FF,vram:0000-0040')
args = ap.parse_args()

raw = open(args.rom, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script(args.script)
nes.run_frames(args.at)

print('at frame %d  r6=%d r7=%d ctrl=%02X mask=%02X scroll=(%d,%d)' % (
    nes.frame, nes.r[6], nes.r[7], nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y))
for spec in args.addrs.split(','):
    spec = spec.strip()
    if not spec:
        continue
    if spec.startswith('vram:'):
        lo, hi = spec[5:].split('-')
        src = nes.vram; base = 0
    else:
        lo, hi = spec.split('-')
        lo = int(lo, 16); hi = int(hi, 16)
        if lo < 0x2000:
            src = nes.ram; base = 0
        elif lo < 0x6000:
            src = nes.sram5; base = 0x5000
        elif lo < 0x8000:
            src = nes.wram; base = 0x6000
        else:
            src = nes.vram; base = 0
    a = lo
    b = hi
    print('--- $%04X-$%04X ---' % (a, b))
    while a <= b:
        row = src[(a - base) & (len(src) - 1):(a - base) & (len(src) - 1) + 16]
        print('  %04X: %s' % (a, ' '.join('%02X' % x for x in row)))
        a += 16