#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""recscreen_probe.py — 跑到记录码界面(b2400) dump  nametable + CHR-RAM + MMC3 页
用途: 读nametable瓦片号 -> 字形id -> 反推字表基址
"""
import sys, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)

BTN = {'A': 1, 'B': 2, 'SELECT': 4, 'START': 8, 'UP': 16, 'DOWN': 32, 'LEFT': 64, 'RIGHT': 128}

# 帧计划: 标题等 ~950 帧, 按 START 进入登记记录界面, 再到 2400
plan = [(950, BTN['START'], 8), (960, 0, 9999)]

f = 0
target = 2400
for sf, btn, hold in plan:
    if sf > target:
        break
    while f <= sf and f <= target:
        if f >= sf:
            nes.btn_script.append((f, btn, hold))
        nes.run_frames(1)
        f += 1
while f < target:
    nes.run_frames(1)
    f += 1

print('frame=%d r6=0x%02X r7=0x%02X' % (f, nes.r[6], nes.r[7]))
print('CPU $9800 -> PRG 0x%X ; CPU $B700 -> PRG 0x%X' % (
    nes.r[6]*0x2000 + 0x1800, nes.r[7]*0x2000 + 0x3700))

# nametable 0 (vram[0:0x400]) rows 17-23, 每行 32 瓦片
nt = bytes(nes.vram[0:0x400])
print('--- nametable rows 16-24 ---')
for row in range(16, 25):
    tiles = nt[row*32:(row+1)*32]
    print('r%02d: %s' % (row, ' '.join('%02X' % t for t in tiles)))

chrram = bytes(nes.chrram)
open(_os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '跑测', 'rec2400.chr'), 'wb').write(chrram)
print('chrram -> 跑测/rec2400.chr')

# CHR tile 0x100+ 非零计数 (字形上传区)
nz = sum(1 for i in range(0x100, 0x200) if any(chrram[i*16:(i+1)*16]))
print('PT1 tile 0x100-0x1FF 非零: %d' % nz)