#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""chrdump.py — 跑到目标帧 dump CHR-RAM + PPU 状态 + nametable
用法: python chrdump.py <frame> <script_file|None> <out_prefix>
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE) + '/工具链')
sys.path.insert(0, HERE + '/../工具链')
from nesemu import NES
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg


ROM = romcfg.resolve_rom('original')
target = int(sys.argv[1])
script_file = sys.argv[2] if len(sys.argv) > 2 else ''
out = sys.argv[3] if len(sys.argv) > 3 else _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '跑测', 'chrdump')

BTN = {'A':1,'B':2,'SELECT':4,'START':8,'UP':16,'DOWN':32,'LEFT':64,'RIGHT':128}
script = []
if script_file and script_file != 'None':
    for line in open(script_file):
        line = line.strip()
        if not line or ':' not in line:
            continue
        for item in line.split(','):
            item = item.strip()
            if not item:
                continue
            fp, _, rest = item.partition(':')
            bp, _, hp = rest.partition(':')
            b = 0
            for t in bp.split('+'):
                t = t.strip().upper()
                if t in BTN:
                    b |= BTN[t]
            hold = int(hp) if hp.strip() else 9999
            script.append((int(fp), b, hold))

raw = open(ROM, 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)
f = 0
for sf, btn, hold in script:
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

chrram = bytes(nes.chrram)
open(out + '.chr', 'wb').write(chrram)
print('frame=%d  chrram %d bytes -> %s.chr' % (f, len(chrram), out))

# 统计 CHR-RAM 非零瓦片数
nz = sum(1 for i in range(512) if any(chrram[i*16:(i+1)*16]))
print('CHR-RAM 非零 8x8 瓦片数: %d/512' % nz)

# 前 32 个非零瓦片的 ASCII 预览
def asc_tile(t, out8):
    rows = []
    for y in range(8):
        p0 = chrram[t*16+y]; p1 = chrram[t*16+8+y]
        rows.append(''.join(' .oO@#'[(((p0>>(7-x))&1) | (((p1>>(7-x))&1)<<1))&3] for x in range(8)))
    return rows
shown = 0
for t in range(512):
    if any(chrram[t*16:(t+1)*16]):
        print('--- CHR tile 0x%02X (addr $%04X) ---' % (t, t*16))
        for r in asc_tile(t, None):
            print('   |' + r + '|')
        shown += 1
        if shown >= 8:
            break
print('(仅预览前 8 个非零瓦片)')

# PPU/VRAM 状态摘要
nt0 = bytes(nes.ppu_ram[0:0x400]) if hasattr(nes, 'ppu_ram') else b''
print('has ppu_ram:', hasattr(nes, 'ppu_ram'), 'nt len', len(nt0))
print('PPUCTRL=$%02X scroll regs?' % nes.ram[0] if False else '')