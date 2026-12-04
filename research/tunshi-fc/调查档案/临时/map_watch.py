#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_watch.py — 定点监视固定 bank 对切换窗口例程的调用（如 $8512=$E889 的「装载/绘制」例程）：
进入时记录 r6/r7(=映射到 $8000-$9FFF/$A000-$BFFF 的 8KB page)，调用期间记录
  - 所有 $8000-$BFFF 读（reader PC + 地址 + 当时 r6/r7）→ PRG 文件偏移 = 数据源
  - 所有 $2007 写（ppu 地址 + val）
用法: python map_watch.py --frames 2400 --script "60:8:6" --call 8512
"""
import argparse, collections, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=2400)
ap.add_argument('--script', default='')
ap.add_argument('--call', default='8512')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_watch.txt')
ap.add_argument('--maxhits', type=int, default=3000)
args = ap.parse_args()

calls = set(int(x, 16) for x in args.call.split(','))
raw = open(romcfg.resolve_rom('original'), 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)
nes.btn_script = parse_script(args.script)

hits = []
in_call = False
base_sp = 0
cur = None
reads = collections.Counter()
ppuw = collections.Counter()
orig_step = nes.step
orig_read = nes.read


def foff(a):
    if a < 0xA000:
        return 0x10 + nes.r[6] * 0x2000 + (a - 0x8000)
    return 0x10 + nes.r[7] * 0x2000 + (a - 0xA000)


def myread(a):
    v = orig_read(a)
    if in_call and 0x8000 <= a <= 0xBFFF:
        reads[(cur, a, nes.pc, foff(a))] += 1
    return v
nes.read = myread

orig_ppu = nes.ppu_write
def myppu(addr, val):
    if in_call and (addr & 7) == 7:
        ppuw[(cur, nes.ppu_addr & 0x3FFF, nes.pc)] += 1
    orig_ppu(addr, val)
nes.ppu_write = myppu

def mystep():
    global in_call, base_sp, cur
    pc = nes.pc
    if pc in calls and not in_call:
        in_call = True
        base_sp = nes.sp
        cur = (nes.frame, pc, nes.r[6], nes.r[7])
        hits.append(cur)
    orig_step()
    if in_call and nes.sp >= base_sp:
        in_call = False
nes.step = mystep

ok = nes.run_frames(args.frames)
L = ['halist=%s reason=%s frames=%d hits=%d' % (ok, nes.halt_reason or '-', nes.frame, len(hits))]
bankcnt = collections.Counter((h[2], h[3], h[0]) for h in hits)
L.append('命中帧的 (r6,r7) → 16KB bank: ')
g = collections.Counter()
for h in hits:
    g[h[2] // 2] += 1
for b, c in g.most_common(12):
    L.append('  bank%02d (r6=%02X r7=%02X) file 0x%05X-0x%05X  x%d' % (
        b, b * 2, b * 2 + 1, 0x10 + b * 0x4000, 0x10 + b * 0x4000 + 0x3FFF, c))
L.append('PPU $2007 写入（调用内），按 (page, pc) top 10:')
for k, c in ppuw.most_common(10):
    L.append('  ppu$%04X writerPC=%04X x%d' % (k[1], k[2], c))
L.append('切换窗口读 top 50（按计数）:')
for k, c in reads.most_common(50):
    L.append('  @$%04X (file 0x%05X) readerPC=%04X  x%d' % (k[1], k[3], k[2], c))
L.append('切换窗口读地址区间（按 file off 集合大小）:')
offs = sorted(set(k[3] for k in reads))
if offs:
    L.append('  min=0x%05X max=0x%05X count=%d' % (offs[0], offs[-1], len(offs)))
out = '\n'.join(L)
open(args.out, 'w', encoding='utf-8').write(out)
print(out)
print('[ok] ->', args.out)