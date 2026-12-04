#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_recordcode.py — 长跑进入「记录码」界面, 定位数字字形 (瓦片 0x01-0x09) 的 PRG 源
(只读 ROM; 只落 txt 到本目录)

方法: NES(trace=True) 利用内置 log_vram = (frame, pc, addr, val, recent_reads)
      addr<0x2000 为 CHR 写; 0x2000-0x3EFF 为 NT 写; >=0x3F00 为调色板
      recent_reads = [(addr,val,pc)] 是"该写之前最近的读", 用来反查数据源 PC
"""
import os, sys, collections
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
from nesemu import NES           # noqa: E402
from play import parse_script     # noqa: E402
import render                     # noqa: E402

FRAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 900
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else '60:8'

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)


def r8(b):
    return [''.join('#' if (b[i] >> x) & 1 else '.' for x in range(8)) for i in range(8)]


nes = NES(raw, fixed_mode='A', trace=True)
nes.btn_script = parse_script(SCRIPT)
P('[run] frames=%d script=%s' % (FRAMES, SCRIPT))
ok = nes.run_frames(FRAMES)
P('[run] ok=%s halt=%s' % (ok, nes.halt_reason or '-'))
P('[run] log_vram=%d log_nmi=%d log_bank=%d' % (len(nes.log_vram), len(nes.log_nmi), len(nes.log_bank)))

# ---------- 分类 ----------
CHRW = [e for e in nes.log_vram if e[2] < 0x2000]
NTW = [e for e in nes.log_vram if 0x2000 <= e[2] < 0x3F00]
PALW = [e for e in nes.log_vram if e[2] >= 0x3F00]
P('VRAM writes: CHR=%d NT=%d PAL=%d' % (len(CHRW), len(NTW), len(PALW)))

P('')
P('===== CHR 写按帧统计 =====')
cf = collections.Counter(e[0] for e in CHRW)
for f in sorted(cf):
    P('  帧%-4d CHR写=%-5d' % (f, cf[f]))
P('===== NT 写按帧统计 (只列有写的帧) =====')
nf = collections.Counter(e[0] for e in NTW)
for f in sorted(nf):
    P('  帧%-4d NT写=%-5d' % (f, nf[f]))

# ---------- CHR 写: 帧 >=250 的部分 (对话/记录码字库) ----------
P('')
P('===== 帧>=250 的 CHR 写: 按 (帧, writerPC, 源readerPC) 聚合 =====')
agg = collections.defaultdict(list)
for (fr, pc, addr, val, rr) in CHRW:
    if fr < 250:
        continue
    src = None
    for (ra, rv, rpc) in rr:
        if ra >= 0x8000:
            src = (ra, rv, rpc)
    agg[(fr, pc, src[2] if src else None, src[0] if src else None)].append(addr)
for k in sorted(agg, key=lambda x: (x[0], str(x))):
    v = agg[k]
    P('  帧%-4d writerPC=%04X readerPC=%s srcAddr=%s n=%-5d ppu=%04X-%04X' % (
        k[0], k[1], '%04X' % k[2] if k[2] else 'FILL',
        '%04X' % k[3] if k[3] else '-', len(v), min(v) & 0x1FFF, max(v) & 0x1FFF))

# ---------- 全时段: 每个 CHR 瓦片的"最后一次"写入源 ----------
P('')
P('===== CHR 瓦片 <- 最后一次写入 (帧, writerPC, readerPC, srcAddr, r6/r7 推算) =====')


def poff(a):
    return nes.prg_off(a)


# 需要 r6/r7: 重跑一次并记录? 这里用 log_bank 近似
bankev = nes.log_bank
P('  bank 事件数=%d; 前 60 条:' % len(bankev))
for e in bankev[:60]:
    P('   ' + str(e))

lastw = {}
for (fr, pc, addr, val, rr) in CHRW:
    t = addr & 0x1FFF
    src = None
    for (ra, rv, rpc) in rr:
        if ra >= 0x8000:
            src = (ra, rv, rpc)
    lastw[t] = (fr, pc, src, val)
P('  瓦片总数被写=%d' % len(lastw))
for t in sorted(lastw):
    if t >= 0x40:
        continue
    fr, pc, src, val = lastw[t]
    if src:
        ra, rv, rpc = src
        P('  tile %04X 末次 f%-4d writer=%04X reader=%04X LD %04X=%02X prg=%05X file=%05X' % (
            t, fr, pc, rpc, ra, rv, poff(ra), poff(ra) + 0x10))
    else:
        P('  tile %04X 末次 f%-4d writer=%04X <FILL/常量>' % (t, fr, pc))

# ---------- 末态 CHR-RAM 渲染 (tile 0x00-0x2F) ----------
P('')
P('===== 末态 CHR-RAM tile 0x00-0x2F 渲染 =====')
for i in range(0x30):
    b = nes.chrram[i * 8:i * 8 + 8]
    if not any(b):
        continue
    P('--- tile %02X (chr %04X) hex=%s' % (i, i * 8, b.hex(' ')))
    for r in r8(b):
        P('     ' + r)

# ---------- NT 末态 csv ----------
P('')
P('===== NT0 末态 (32x30 瓦片索引) =====')
for y in range(30):
    P('  ' + ' '.join('%02X' % nes.vram[y * 32 + x] for x in range(32)))
P('===== NT1 末态 =====')
for y in range(30):
    P('  ' + ' '.join('%02X' % nes.vram[0x400 + y * 32 + x] for x in range(32)))

open(os.path.join(HERE, 'title_font_recordcode.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('[ok] -> title_font_recordcode.txt (%d lines)' % len(OUT))
print('\n'.join(OUT[:40]))