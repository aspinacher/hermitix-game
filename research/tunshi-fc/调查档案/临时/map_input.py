#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_input.py — 输入链路探针：每帧报 $F5(新按)/$F7(当前)/$19/$E0队列/task/sub。
用法: python map_input.py --frames 400 --script "60:8:6"
"""
import argparse, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=400)
ap.add_argument('--script', default='')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_input.txt')
args = ap.parse_args()

raw = open(romcfg.resolve_rom('original'), 'rb').read()
nes = NES(raw, fixed_mode='A', trace=True)
nes.btn_script = parse_script(args.script)
lines = []
prev = None


def cb(n):
    global prev
    key = (n.btn_state, n.ram[0xF5], n.ram[0xF7], n.ram[0x32], n.ram[0x33], n.ram[0xFF])
    lines.append('f%-5d btn=%02X new=$%02X cur=$%02X FF=%02X task=%02X sub=%02X q=%s' % (
        n.frame, n.btn_state, n.ram[0xF5], n.ram[0xF7], n.ram[0xFF], n.ram[0x32], n.ram[0x33],
        ' '.join('%02X' % n.ram[0xE0 + i] for i in range(8))))


ok = nes.run_frames(args.frames, on_frame=cb)
out = '\n'.join(lines)
open(args.out, 'w', encoding='utf-8').write(out)
print(out[:3000])
print('[ok] ->', args.out)