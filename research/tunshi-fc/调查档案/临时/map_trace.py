#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_trace.py — 地图数据动态取证（只读 ROM；写盘仅落日志到指定目录）

用 nesemu 跑帧，捕获：
  - NT(命名表) $2007 写：pc + 写前 PRG 读环(recent_reads) + ppu 地址 + val
  - CHR-RAM $2007 写：同上（瓦片上传）
  - MMC3 分页事件（$8000/$8001 写）
  - 每帧: r[0..7]、$2006 目标、task($32)/sub($33)
然后：
  - 找「地图装载突发」(短窗口内 NT 写 >= 阈值) → 报该突发的 pc 集合 / 源 PRG 地址集合
  - 把源 PRG 地址换算成 CPU 窗口 → PRG 文件偏移，推断该突发读取的数据块区间
用法: python map_trace.py --frames 3000 --script "90:8:5,1200:8:5" --out 跑测/map_trace.txt
"""
import argparse, os, sys, collections, bisect
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--frames', type=int, default=3000)
ap.add_argument('--script', default='')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/map_trace.txt')
ap.add_argument('--burst', type=int, default=400, help='NT 写突发阈值')
ap.add_argument('--fixed', default='A', choices=['A', 'B'])
args = ap.parse_args()

raw = open(args.rom, 'rb').read()
nes = NES(raw, fixed_mode=args.fixed, trace=True)
nes.btn_script = parse_script(args.script)

log = []                       # 文本日志
nt_w = []                      # (frame, pc, ppu_addr, val, recent_reads)
chr_w = []
frames_info = {}               # frame -> (r tuple, task, sub, ctrl, mask, sx, sy)
bank_events = []

def rd(a): return nes.read(a)

orig_step = nes.step
def mystep():
    orig_step()
nes.step = orig_step

# 直接在引擎层面钩写：wrap nes.ppu_write
orig_ppu_write = nes.ppu_write
def my_ppu_write(addr, val):
    if addr & 7 == 7:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            if len(chr_w) < 120000:
                chr_w.append((nes.frame, nes.pc, a, val, list(nes.recent_reads)))
        elif a < 0x3F00:
            if len(nt_w) < 200000:
                nt_w.append((nes.frame, nes.pc, 0x2000 + nes.nt_index(a), val, list(nes.recent_reads)))
    orig_ppu_write(addr, val)
nes.ppu_write = my_ppu_write

orig_mw = nes.mapper_write
def my_mw(addr, val):
    if 0x8000 <= addr <= 0x9FFF:
        bank_events.append((nes.frame, nes.pc, addr, val, list(nes.r)))
    orig_mw(addr, val)
nes.mapper_write = my_mw

def cb(n):
    frames_info[n.frame] = (tuple(n.r), n.ram[0x32], n.ram[0x33], n.ctrl, n.mask, n.scroll_x, n.scroll_y)

ok = nes.run_frames(args.frames, on_frame=cb)
log.append('### run halted=%s reason=%s frames=%d' % (ok, nes.halt_reason or '-', nes.frame))
log.append('total NT writes=%d CHR writes=%d bank_events=%d' % (len(nt_w), len(chr_w), len(bank_events)))

def win_off(cpu):
    """cpu → PRG(相对 0x10)偏移"""
    try:
        return nes.prg_off(cpu)
    except Exception:
        return None

# ---------- 突发检测 ----------
def bursts(seq, thr):
    out = []
    i = 0
    n = len(seq)
    while i < n:
        j = i
        while j < n and seq[j][0] == seq[i][0] or (j < n and seq[j][0] - seq[i][0] <= 2):
            j += 1
        # 简化: 以 frame 差<=2 归并
        if j - i >= thr:
            out.append((i, j))
        i = j
    return out

# 重新按 frame 窗口分块（相邻写）
def group_burst(seq, thr, maxgap=3):
    out = []
    i = 0
    n = len(seq)
    while i < n:
        j = i
        while j + 1 < n and seq[j + 1][0] - seq[j][0] <= maxgap:
            j += 1
        if j - i + 1 >= thr:
            out.append((i, j))
        i = j + 1
    return out

for name, seq, thr in (('NT', nt_w, args.burst), ('CHR', chr_w, args.burst)):
    bs = group_burst(seq, thr)
    log.append('### %s bursts>=%d: %d 个' % (name, thr, len(bs)))
    for i, j in bs:
        f0, f1 = seq[i][0], seq[j][0]
        pcs = collections.Counter(e[1] for e in seq[i:j + 1])
        pa = collections.Counter(e[2] for e in seq[i:j + 1])
        # 源读取聚合
        src = collections.Counter()
        srcoff = collections.Counter()
        for e in seq[i:j + 1]:
            for (ra, rv, rpc) in e[4]:
                if ra >= 0x8000:
                    src[(rpc, ra, rv)] += 1
        log.append('  --- %s burst frames %d..%d writes=%d pcs=%d ppu_ranges=%s' % (
            name, f0, f1, j - i + 1, len(pcs),
            ' '.join('%04X-%04X' % (min(k for k in [p]), max(k for k in [p])) if False else
                     ('%04X' % k) for k in sorted(pa)[:1] + sorted(pa)[-1:])))
        log.append('      pc top: ' + ', '.join('%04X:%d' % (p, c) for p, c in pcs.most_common(6)))
        log.append('      reads top: ' + ', '.join('pc%04X@%04X=%02X:%d' % (k[0], k[1], k[2], c) for k, c in src.most_common(14)))

# ---------- CHR 上传源（瓦片数据源）----------
if chr_w:
    pcs = collections.Counter(e[1] for e in chr_w)
    log.append('### CHR writer PCs: ' + ', '.join('%04X:%d' % (p, c) for p, c in pcs.most_common(12)))
    # 第一次上传突发前的读取环
    f0 = chr_w[0][0]
    log.append('### CHR first write frame=%d' % f0)
    # 找 frame==f0 的写集合，看读源
    e0 = [e for e in chr_w if e[0] == f0][:60]
    src = collections.Counter()
    for e in e0:
        for (ra, rv, rpc) in e[4]:
            if ra >= 0x8000:
                src[(rpc, ra)] += 1
    log.append('  reads top: ' + ', '.join('pc%04X@%04X:%d' % (k[0], k[1], c) for k, c in src.most_common(16)))

# ---------- NT writer PCs（地图渲染例程）----------
if nt_w:
    pcs = collections.Counter(e[1] for e in nt_w)
    log.append('### NT writer PCs (top 25): ' + ', '.join('%04X:%d' % (p, c) for p, c in pcs.most_common(25)))

# ---------- 分页事件 ----------
log.append('### bank events (%d):' % len(bank_events))
for e in bank_events[:80]:
    log.append('  f%d pc=%04X %s=%02X r=%s' % (e[0], e[1], hex(e[2]), e[3],
              ','.join('%d' % x for x in e[4])))

# ---------- 关键帧快照 ----------
sel = [0, args.frames // 4, args.frames // 2, args.frames - 1]
for f in sel:
    if f in frames_info:
        r, t, s, c, m, sx, sy = frames_info[f]
        log.append('### frame %d: r=%s task=%02X sub=%02X ctrl=%02X mask=%02X scroll=(%d,%d)' % (
            f, ','.join(str(x) for x in r), t, s, c, m, sx, sy))

os.makedirs(os.path.dirname(args.out), exist_ok=True)
with open(args.out, 'w', encoding='utf-8') as fo:
    fo.write('\n'.join(log))
print('\n'.join(log[:40]))
print('[ok] -> %s (%d lines)' % (args.out, len(log)))