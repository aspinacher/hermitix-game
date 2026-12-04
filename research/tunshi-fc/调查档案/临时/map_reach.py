#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_reach.py — 跑到野外地图：跑帧 + 任务态时间线 + NT/CHR 写突发检测 + 突发源 PRG 地址。
trace=False 提速。读钩子只记录「固定 bank 代码(pc>=C000) 读切换窗口($8000-$BFFF)」。
用法: python map_reach.py --frames 3000 --script "60:8:6,400:1:6" --out 跑测/map_reach.txt
"""
import argparse, collections, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=3000)
ap.add_argument('--script', default='')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_reach.txt')
ap.add_argument('--thr', type=int, default=250)
args = ap.parse_args()

raw = open(romcfg.resolve_rom('original'), 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)
nes.btn_script = parse_script(args.script)

per = collections.defaultdict(lambda: [collections.Counter(), collections.Counter()])
tl = []
lastwin = {}

orig_read = nes.read
def myread(a):
    v = orig_read(a)
    if 0x8000 <= a <= 0xBFFF and nes.pc >= 0xC000:
        lastwin[nes.frame] = (a, nes.prg_off(a), nes.pc)
    return v
nes.read = myread

orig_ppu = nes.ppu_write
def myppu(addr, val):
    if addr & 7 == 7:
        pa = nes.ppu_addr & 0x3FFF
        if pa < 0x2000:
            per[nes.frame][0][nes.pc] += 1
        elif pa < 0x3F00:
            per[nes.frame][1][nes.pc] += 1
    orig_ppu(addr, val)
nes.ppu_write = myppu

prev = None
def cb(n):
    global prev
    k = (n.ram[0x32], n.ram[0x33], n.ctrl, n.mask, n.r[6], n.r[7])
    if k != prev:
        tl.append('f%-5d task=%02X sub=%02X ctrl=%02X mask=%02X r6=%02X r7=%02X chrW=%d ntW=%d' % (
            n.frame, n.ram[0x32], n.ram[0x33], n.ctrl, n.mask, n.r[6], n.r[7],
            sum(per[n.frame][0].values()), sum(per[n.frame][1].values())))
        prev = k

ok = nes.run_frames(args.frames, on_frame=cb)
L = ['halist=%s reason=%s frames=%d' % (ok, nes.halt_reason or '-', nes.frame)]
L += tl
# 突发
for tag, idx in (('CHR', 0), ('NT', 1)):
    frs = [f for f in sorted(per) if sum(per[f][idx].values()) > 0]
    runs = []
    i = 0
    while i < len(frs):
        j = i
        while j + 1 < len(frs) and frs[j + 1] - frs[j] <= 3:
            j += 1
        tot = sum(sum(per[f][idx].values()) for f in frs[i:j + 1])
        if tot >= args.thr:
            runs.append((frs[i], frs[j], tot))
        i = j + 1
    L.append('### %s bursts >= %d: %d' % (tag, args.thr, len(runs)))
    for f0, f1, tot in runs:
        pcs = collections.Counter()
        for f in range(f0, f1 + 1):
            pcs.update(per[f][idx])
        src = collections.Counter()
        for f in range(f0, f1 + 1):
            e = lastwin.get(f)
            if e:
                src[e] += 1
        L.append('  f%d..%d writes=%d pcs=%s' % (f0, f1, tot,
              ','.join('%04X:%d' % x for x in pcs.most_common(5))))
        L.append('      src=%s' % ','.join('@%04X(f%05X,pc%04X):%d' % (e[0], e[1], e[2], c)
                                            for e, c in src.most_common(8)))
out = '\n'.join(L)
open(args.out, 'w', encoding='utf-8').write(out)
print(out[-4000:])
print('[ok] ->', args.out)