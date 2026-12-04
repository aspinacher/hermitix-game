#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_pcflow.py — 帧8/10/11 上传期 PC 流精确重建(只读 ROM; 只落日志到本目录)
hook step() 记录 (frame, pc) 及该指令的 PRG 数据读, 只保留 PC ∈ [lo,hi] ∪ 调用者窗口.
用法: python title_font_pcflow.py --frame 10 --n 400
"""
import argparse, os, sys, collections
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, '工具链'))
from nesemu import NES                     # noqa: E402
import romtool as R                        # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument('--frame', type=int, default=10)
ap.add_argument('--n', type=int, default=400)
ap.add_argument('--lo', type=lambda s: int(s, 16), default=0xC4A0)
ap.add_argument('--hi', type=lambda s: int(s, 16), default=0xC690)
args = ap.parse_args()

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
FB = (len(prg) // 0x4000 - 1) * 0x4000
nes = NES(raw, fixed_mode='A', trace=False)

st = {'frame': 0, 'pc': 0, 'reads': []}
_read, _step = nes.read, nes.step


def rd(a):
    v = _read(a)
    if a >= 0x8000:
        st['reads'].append((a, v, nes.prg_off(a) + 0x10))
    return v


def stp():
    st['pc'] = nes.pc
    st['reads'] = []
    _step()


nes.read = rd
nes.step = stp

log = []   # (frame, pc, reads, r6, r7)


def on_frame(n):
    st['frame'] = n.frame
    # flush


# 用 run_frames 逐指令采样: 包一层 scanline 不便, 改为在 step 里直接 append
def stp2():
    st['pc'] = nes.pc
    st['reads'] = []
    _step()
    log.append((st['frame'], st['pc'], list(st['reads']), nes.r[6], nes.r[7]))


nes.step = stp2
nes.btn_script = []


def on_frame(n):
    st['frame'] = n.frame


nes.run_frames(args.frame + 1, on_frame=on_frame)

# 只保留下标 pc 在 [lo,hi] 的, 且帧 == args.frame 的指令
sel = [e for e in log if e[0] == args.frame and args.lo <= e[1] <= args.hi]
print('[pcflow] frame=%d 区间内指令=%d / 总指令=%d' % (args.frame, len(sel), len(log)))
print('===== PC 流(帧%d, %04X-%04X) 前 %d 条 =====' % (args.frame, args.lo, args.hi, args.n))
for i, (fr, pc, rds, r6, r7) in enumerate(sel[:args.n]):
    d = R.decode(prg, FB + (pc - 0xC000), pc)
    if d is None:
        txt = '.byte $%02X' % prg[FB + (pc - 0xC000)]
    else:
        txt = '%-8s %s' % (' '.join('%02X' % x for x in d['bytes']), R.fmt_insn(d))
    rd_s = ''
    if rds:
        rd_s = '   ; RD ' + ' '.join('%04X=%02X(f=%05X)' % (a, v, f) for a, v, f in rds)
    print('%4d  %04X  %-26s r6=%-3d r7=%-3d%s' % (i, pc, txt, r6, r7, rd_s))

# 指令直方图
c = collections.Counter(e[1] for e in sel)
print('\n===== 区间内 PC 直方图 =====')
for pc, n in c.most_common(40):
    d = R.decode(prg, FB + (pc - 0xC000), pc)
    txt = R.fmt_insn(d) if d else '?'
    print('  %04X x%-6d %s' % (pc, n, txt))

# 关键: 连续 JSR $C63A 之间的指令
print('\n===== $C63A 调用的前驱/后继指令统计 =====')
prevpc = collections.Counter()
after = collections.Counter()
idx = [i for i, e in enumerate(log) if e[1] == 0xC63A and e[0] == args.frame]
for i in idx[:400]:
    # 前一条在区间内的指令
    j = i - 1
    while j >= 0 and not (args.lo <= log[j][1] <= args.hi):
        j -= 1
    if j >= 0:
        prevpc[log[j][1]] += 1
print('  前驱: %s' % {('%04X' % k): v for k, v in prevpc.items()})