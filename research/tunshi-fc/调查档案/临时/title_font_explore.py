#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_explore.py — 试多种按键序列, 找到能越过标题屏并触发 0x1D400 字库上传的输入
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

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)


def poff(a):
    return None


SCRIPTS = [
    '60:8:5',
    '60:8:5,120:8:5',
    '60:8:5,90:1:5,150:8:5',
    '60:8:5,200:8:5',
    '60:8:5,120:1:5',
    '30:8:5,60:8:5,90:8:5,120:8:5,150:8:5',
    '60:8:5,150:1:5,300:8:5',
]

ST = {'frame': 0, 'pc': 0, 'cur': [], 'last': []}
for SCRIPT in SCRIPTS:
    nes = NES(raw, fixed_mode='A', trace=True)
    nes.btn_script = parse_script(SCRIPT)
    CHRW = []
    ST['frame'] = 0

    def on_frame(n):
        ST['frame'] = n.frame
    nes.run_frames(700, on_frame=on_frame)
    CHRW = [e for e in nes.log_vram if e[2] < 0x2000]
    NTW = [e for e in nes.log_vram if 0x2000 <= e[2] < 0x3F00]
    late = [e for e in CHRW if e[0] > 20]
    P('')
    P('===== script=%s =====' % SCRIPT)
    P('  CHR写=%d (帧>20 的=%d) NT写=%d' % (len(CHRW), len(late), len(NTW)))
    P('  帧>20 CHR 写明细 (帧, pc, ppu, 值):')
    for e in late[:80]:
        P('    f%-4d pc=%04X ppu=%04X val=%02X' % (e[0], e[1], e[2], e[3]))
    P('  末态 NT0 第5/11/12/18/20/21/23 行瓦片索引:')
    for y in (5, 11, 12, 18, 20, 21, 23):
        P('    r%02d %s' % (y, ' '.join('%02X' % nes.vram[y * 32 + x] for x in range(32))))
    P('  ctrl=%02X mask=%02X scroll=(%d,%d) mirror_v=%s' % (
        nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y, nes.mirror_vertical))
    # CHR 瓦片 0x00-0x20 是否含数字
    dig = {}
    for i in range(0x20):
        b = bytes(nes.chrram[i * 8:i * 8 + 8])
        dig[i] = b
    refs = {0x1D400 + i * 8: bytes(prg[0x1D400 + i * 8:0x1D408 + i * 8]) for i in range(0x20)}
    hit = []
    for i, b in dig.items():
        if not any(b):
            continue
        for o, rb in refs.items():
            if b == rb:
                hit.append((i, o))
    P('  CHR tile 0x00-0x1F 命中 0x1D400 字库的: %s' % (
        ' '.join('tile%02X<-prg%05X' % h for h in hit) or '无'))

open(os.path.join(HERE, 'title_font_explore.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('[ok] -> title_font_explore.txt (%d lines)' % len(OUT))
print('\n'.join(OUT[:20]))
