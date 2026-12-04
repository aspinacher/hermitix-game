#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""tasktrace.py — 主任务记录/切换点运行时取证（只读）

架构背景（固定 bank $C2B0 静态实证）：
  主循环每帧等 NMI($20>=4, $31 由 NMI 置位) → 执行当前任务：
    任务记录 stride=4, 索引 = $32*4：
      $20+X=状态(8=全新进入→直接跳 $22/$23 入口; 2=运行中→恢复栈)
      $21+X=?  $22/$23=入口地址或已保存栈指针
      $32=当前任务id  $33=子状态
      $34/$35=下一个任务入口(设置后 JSR $C302 生效)
  $C302=任务切换(把 $34/$35 写入当前记录, 置状态8)  $C31A=派生/重启  $C343=让出

监视：
  PC 命中 $C2B0 / $C302 / $C31A
  RAM 写 $21-$3F（任务记录区，$20 每帧热写默认跳过，--watch20 打开）
  帧标记处 dump zp $00-$3F + nt0 首行 + ctrl/mask/scroll

用法: python tasktrace.py --script "90:8:5,1200:8:5,1900:1:40" --frames 3000 \
        --mark 95,300,1205,1500,1950,2400,2900
"""
import argparse, sys, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script

ap = argparse.ArgumentParser()
ap.add_argument('--rom', default=romcfg.resolve_rom('original'))
ap.add_argument('--script', default='')
ap.add_argument('--frames', type=int, default=3000)
ap.add_argument('--mark', default='')
ap.add_argument('--watch20', action='store_true')
ap.add_argument('--out', default=r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/tasktrace.txt')
args = ap.parse_args()
marks = sorted(int(x) for x in args.mark.split(',') if x.strip())

raw = open(args.rom, 'rb').read()
nes = NES(raw, trace=False)          # 关内置追踪提速，watchpoint 自管
nes.btn_script = parse_script(args.script)

log = []
def rd(a): return nes.read(a)
def retaddr():
    lo = rd(0x100 | ((nes.sp + 1) & 0xFF)); hi = rd(0x100 | ((nes.sp + 2) & 0xFF))
    return ((lo | (hi << 8)) + 1) & 0xFFFF
def entry_now():
    return rd(0x34) | (rd(0x35) << 8)
def taskrec():
    x = rd(0x32) * 4
    return x, rd(0x20 + x), rd(0x21 + x), rd(0x22 + x), rd(0x23 + x)

WATCH = {0xC2B0: 'MAINLOOP', 0xC302: 'SWITCH', 0xC31A: 'SPAWN'}
orig_step = nes.step

def mystep():
    pc = nes.pc
    tag = WATCH.get(pc)
    if tag is not None:
        if tag == 'MAINLOOP':
            e = entry_now(); x, st, s21, s22, s23 = taskrec()
            log.append('f%-5d MAINLOOP task=$%02X sub=$%02X st0=$%02X rec(st=%02X 21=%02X 22=%02X 23=%02X) next=%04X' % (
                nes.frame, rd(0x32), rd(0x33), rd(0x20), st, s21, s22, s23, e))
        else:
            e = entry_now()
            fo = 0
            if 0x8000 <= e < 0x10000:
                fo = 0x10 + nes.prg_off(e)
            log.append('f%-5d %-6s ret=%04X next=%04X file=0x%05X task=$%02X sub=$%02X bank=%d/%d' % (
                nes.frame, tag, retaddr(), e, fo, rd(0x32), rd(0x33), nes.r[6], nes.r[7]))
    orig_step()

nes.step = mystep

GAMEVARS = [0x47, 0x5B, 0x6B, 0x7C, 0x84, 0x86, 0x87, 0x89, 0x8A, 0xA0, 0xF7]
orig_write = nes.write
def mywrite(a, v):
    if a in GAMEVARS:
        log.append('f%-5d W $%02X=%02X @pc=%04X task=$%02X sub=$%02X' % (
            nes.frame, a, v & 0xFF, nes.pc, rd(0x32), rd(0x33)))
    orig_write(a, v)

nes.write = mywrite

def cb(n):
    if n.frame in marks:
        zp = ' '.join('%02X' % n.ram[i] for i in range(0, 0x100))
        nt = ' '.join('%02X' % n.vram[i] for i in range(0, 16))
        log.append('### MARK f%d zp00-FF: %s' % (n.frame, zp))
        log.append('### MARK f%d nt0 row0: %s ctrl=%02X mask=%02X scroll=(%d,%d) mirror_v=%s' % (
            n.frame, nt, n.ctrl, n.mask, n.scroll_x, n.scroll_y, n.mirror_vertical))

ok = nes.run_frames(args.frames, on_frame=cb)
log.append('### END halted=%s reason=%s frames=%d' % (ok, nes.halt_reason or '-', nes.frame))

os.makedirs(os.path.dirname(args.out), exist_ok=True)
with open(args.out, 'w', encoding='utf-8') as f:
    f.write('\n'.join(log))

# ---------- 摘要 ----------
print('total log lines=%d -> %s' % (len(log), args.out))
print('--- SWITCH/SPAWN(任务切换点) ---')
for l in log:
    if 'SWITCH' in l or 'SPAWN' in l:
        print(l)
print('--- MAINLOOP 状态变化(去重) ---')
prev = None
for l in log:
    if l.startswith('f') and 'MAINLOOP' in l:
        key = l.split('rec')[1] if 'rec' in l else l
        # 取 task/sub/next 作键
        parts = l.split()
        k = (parts[3], parts[4], parts[-1])
        if k != prev:
            print(l)
            prev = k
print('--- 任务记录写($21-$3F, 除状态热写) 抽样 ---')
shown = 0
for l in log:
    if l.startswith('f') and ' W $' in l:
        print(l)
        shown += 1
        if shown > 60:
            print('...(更多见文件)')
            break
print('--- MARK ---')
for l in log:
    if l.startswith('### MARK'):
        print(l)