#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_tilesrc.py — CHR-RAM 上传源取证：记录每次 $2007(CHR) 写之前、固定 bank 代码
从切换窗口($8000-$BFFF)读到的最后一个地址 → 换算 PRG 文件偏移，重建上传源字节流。
以此判定 tileset 数据格式（2bpp / RLE / XOR / 1bpp）。
用法: python map_tilesrc.py --frames 60 [--script ""]
"""
import argparse, collections, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=60)
ap.add_argument('--script', default='')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_tilesrc.txt')
args = ap.parse_args()

raw = open(romcfg.resolve_rom('original'), 'rb').read()
prg = raw[0x10:]
nes = NES(raw, fixed_mode='A', trace=True)
nes.btn_script = parse_script(args.script)

last_win = {}          # frame -> (addr, file_off, pc, r6, r7)
chr_seq = []           # (frame, ppu_addr, val, src_off)
orig_read = nes.read

def myread(a):
    v = orig_read(a)
    # 固定 bank 代码（pc>=C000）读切换窗口 = 数据读
    if 0x8000 <= a <= 0xBFFF and nes.pc >= 0xC000:
        last_win[nes.frame] = (a, nes.prg_off(a), nes.pc, nes.r[6], nes.r[7])
    return v
nes.read = myread

orig_ppu = nes.ppu_write
def myppu(addr, val):
    if addr & 7 == 7:
        pa = nes.ppu_addr & 0x3FFF
        if pa < 0x2000:
            e = last_win.get(nes.frame)
            off = e[1] if e else None
            chr_seq.append((nes.frame, pa, val, off, nes.pc, nes.r[6], nes.r[7]))
    orig_ppu(addr, val)
nes.ppu_write = myppu

ok = nes.run_frames(args.frames)
lines = ['halist=%s frames=%d CHR writes=%d' % (ok, nes.frame, len(chr_seq))]
# 源偏移流
offs = [e[3] for e in chr_seq]
lines.append('源偏移流（前 80 个）:')
lines.append('  ' + ' '.join('0x%05X' % o if o else '?' for o in offs[:80]))
good = [o for o in offs if o is not None]
if good:
    lines.append('源偏移 min=0x%05X max=0x%05X 连续跨度=%d' % (min(good), max(good), max(good) - min(good)))
    # 检查单调性
    mono = sum(1 for i in range(1, len(good)) if good[i] == good[i - 1] + 1)
    lines.append('单调+1 比例 %d/%d' % (mono, len(good) - 1))
# 每 16 字节一组的源字节（以 chr_seq 第 0 个写的 src 为基）
if good:
    base = None
    for e in chr_seq:
        if e[3] is not None:
            base = e[3]
            break
    lines.append('=== 源文件字节（基 0x%05X, n=512, 16/行）===' % base)
    bs = raw[base:base + 512]
    for i in range(0, len(bs), 16):
        lines.append(' %05X  %s' % (base + i, ' '.join('%02X' % x for x in bs[i:i + 16])))
# CHR 目的地址流
pa = [e[1] for e in chr_seq]
lines.append('CHR 目的地址 min=%04X max=%04X 首个=%04X' % (min(pa), max(pa), pa[0] if pa else 0))
lines.append('分段（r6/r7 变化）:')
prev = None
for f, p, v, o, pc, r6, r7 in chr_seq:
    k = (r6, r7)
    if k != prev:
        lines.append('  f%d r6=%02X r7=%02X CHR$%04X src=%s' % (f, r6, r7, p, ('0x%05X' % o) if o else '?'))
        prev = k
out = '\n'.join(lines)
open(args.out, 'w', encoding='utf-8').write(out)
print(out[:4000])
print('[ok] ->', args.out)