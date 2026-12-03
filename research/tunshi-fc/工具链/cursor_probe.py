#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""cursor_probe.py — 在代码输入界面定位网格光标(7B 瓦片)的探针
用法: python cursor_probe.py --script "..." --at 3000 --window 60
输出: 窗口期内所有 7B 出现位置(区分字段光标 r06 与网格光标 r8-26)"""
import argparse, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nesemu import NES
from play import parse_script
import romcfg

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=None, help='ROM 键名(replica/original)或完整路径；缺省用 rom_config.json 默认')
ap.add_argument('--script', default='')
ap.add_argument('--at', type=int, required=True, help='观测帧')
ap.add_argument('--window', type=int, default=64)
args = ap.parse_args()

args.rom = romcfg.resolve_rom(args.rom)
raw = open(args.rom, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script(args.script)
nes.run_frames(args.at - args.window)
seen = {}
for f in range(args.window):
    nes.run_frames(1)
    for r in range(30):
        for c in range(32):
            if nes.vram[r*32+c] == 0x7B:
                seen.setdefault((r, c), 0)
                seen[(r, c)] += 1
field = [(r, c) for (r, c), n in seen.items() if r < 8]
grid = [(r, c) for (r, c), n in seen.items() if r >= 8]
print('at frame %d window %d:' % (args.at, args.window))
print('  字段光标(7B@r<8):', sorted(field))
print('  网格光标(7B@r>=8):', sorted(grid))
# 转换为网格坐标: 行号 = (r-8)//2, 列号 = (c-5)//2
for (r, c) in sorted(grid):
    print('    r%02d c%02d -> grid(row=%d, col=%d)' % (r, c, (r-8)//2, (c-5)//2))
