#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_emu.py — 用既有仿真器取证固定 bank 的 bank 切换语义与 RAM 常驻表（只读）。

  py map_emu.py trampoline    # 启动后转储 $5100-$5500 并反汇编 $5462
  py map_emu.py wram          # 转储 $6000-$6400 (WRAM)
  py map_emu.py bank32 A      # 把 reg6/reg7 设为 0x32/0x33 后转储 $8000-$9FFF 的实际来源文件偏移
"""
import sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
from nesemu import NES, load_rom

RAW = romcfg.resolve_rom('original')
raw = open(RAW, 'rb').read()
prg = raw[0x10:]


def dis_ram(nes, lo, n, tag=''):
    o = 0
    cpu = lo
    end = lo + n
    while cpu < end:
        # 从 nes 内存取字节喂解码器（用 PRG 视图的绝对地址=RAM 地址）
        b = bytes(nes.read(cpu + i) for i in range(3))
        d = R.decode(b + b'\x00\x00\x00\x00', 0, cpu)
        if d is None:
            cpu += 1
            continue
        print('  R:%04X %-10s %s' % (cpu, R.fmt_insn(d),
                                     ('$%04X' % d['target']) if d['target'] is not None else ''))
        cpu += d['length']


nes = NES(raw, fixed_mode='A', trace=False)
nes.run_frames(30)

cmd = sys.argv[1] if len(sys.argv) > 1 else 'trampoline'

if cmd == 'trampoline':
    print('=== 启动后 mapper-RAM 常驻区 $5100-$5500 ===')
    for base in range(0x5100, 0x5500, 0x20):
        row = ' '.join('%02X' % nes.read(base + i) for i in range(0x20))
        print('  %04X: %s' % (base, row))
    print('=== 反汇编 $5462 (C6E5 的 bank 切换落点) ===')
    dis_ram(nes, 0x5462, 0x30)
elif cmd == 'wram':
    print('=== WRAM $6000-$6400 ===')
    for base in range(0x6000, 0x6400, 0x20):
        row = ' '.join('%02X' % nes.read(base + i) for i in range(0x20))
        print('  %04X: %s' % (base, row))
elif cmd == 'bank32':
    a = int(sys.argv[2], 16)
    b = nes.r[6]
    c = nes.r[7]
    print('before r6=%02X r7=%02X' % (b, c))
    nes.mapper_write(0x8000, 6)
    nes.mapper_write(0x8001, a)
    nes.mapper_write(0x8000, 7)
    nes.mapper_write(0x8001, a + 1)
    print('after  r6=%02X r7=%02X' % (nes.r[6], nes.r[7]))
    for pa in range(0x8000, 0xA000, 0x100):
        fo = 0x10 + nes.r[6] * 0x2000 + (pa - 0x8000)
        row = ' '.join('%02X' % prg[fo - 0x10 + i] for i in range(16))
        print('  CPU %04X (file 0x%05X): %s' % (pa, fo, row))
elif cmd == 'cur':
    print('r6=%02X r7=%02X' % (nes.r[6], nes.r[7]))