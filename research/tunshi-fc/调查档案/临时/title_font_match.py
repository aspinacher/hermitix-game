#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_match.py — 把末态 CHR-RAM 的每个瓦片反查回 PRG 位图源, 并用已知 8x8 字库做 OCR 标注
(只读 ROM; 只落 txt 到本目录)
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

FRAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 95
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else ''
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)


nes = NES(raw, fixed_mode='A', trace=False)
nes.btn_script = parse_script(SCRIPT)
nes.run_frames(FRAMES)
P('[state] frames=%d script=%s ctrl=%02X mask=%02X scroll=(%d,%d) mirror_v=%s' % (
    FRAMES, SCRIPT or '-', nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y, nes.mirror_vertical))

# ---------- 建立 8x8 参考字库: prg 线性 8B/tile ----------
REF = {}          # bytes -> (prg_off, label)
LABELS = {}
# 0x1D400 区: 已实证为 ASCII 数字/字母 (tile 0x00='0' ... )
for i in range(0x80):
    o = 0x1D400 + i * 8
    b = bytes(prg[o:o + 8])
    if any(b):
        REF.setdefault(b, (o, 'A_1D400_%02X' % i))
# 0x3DA00 区 (帧300-302 第二段)
for i in range(0x40):
    o = 0x3DA00 + i * 8
    b = bytes(prg[o:o + 8])
    if any(b):
        REF.setdefault(b, (o, 'A_3DA00_%02X' % i))
# 0x37200-0x37FFF 标题块: 线性 8B/tile
for i in range(0, 0xE00, 8):
    o = 0x37200 + i
    b = bytes(prg[o:o + 8])
    if any(b):
        REF.setdefault(b, (o, 'T_%05X' % o))


def find_all(pat):
    hits = []
    st = 0
    while True:
        p = prg.find(pat, st)
        if p < 0:
            break
        hits.append(p)
        st = p + 1
    return hits


# ---------- 反查 CHR 瓦片 ----------
P('')
P('===== CHR-RAM 瓦片 -> PRG 位图源 (非零瓦片) =====')
rows = []
for t in range(0x400):
    b = bytes(nes.chrram[t * 8:t * 8 + 8])
    if not any(b):
        continue
    hits = find_all(b)
    ref = REF.get(b)
    rows.append((t, b, hits, ref))
for t, b, hits, ref in rows:
    P('  tile %03X chr=%04X  hex=%s' % (t, t * 8, b.hex(' ')))
    P('      PRG副本: %s' % (' '.join('%05X' % h for h in hits[:8]) or '无'))
    if ref:
        P('      参考字库: prg %05X  label=%s' % (ref[0], ref[1]))

# ---------- 用 ASCII 标注 NT ----------
P('')
P('===== NT0 解码 (瓦片 -> 参考字库标签; ?=未知) =====')
tmap = {t: (ref[1] if ref else None) for t, b, hits, ref in rows}


def lab(t):
    if t == 0x0A:
        return ' '
    r = tmap.get(t)
    if r is None:
        # 再查零瓦片
        if not any(nes.chrram[t * 8:t * 8 + 8]):
            return '_'
        return '?'
    return r


for y in range(30):
    line = []
    for x in range(32):
        t = nes.vram[y * 32 + x]
        line.append(lab(t))
    P('  r%02d %s' % (y, ' '.join(line)))

open(os.path.join(HERE, 'title_font_match.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('[ok] -> title_font_match.txt (%d lines)' % len(OUT))
print('\n'.join(OUT[:30]))