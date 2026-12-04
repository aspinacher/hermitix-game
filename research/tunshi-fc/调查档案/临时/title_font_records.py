#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_records.py — 0x37E00 上传源 vs 组1/组2 记录比对 + ASCII 渲染 + 数字字形定位
(只读 ROM; 只落 txt 到本目录)
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]

OUT = []


def P(s=''):
    OUT.append(s)


def render32(blk):
    """32B 记录 -> 16x16 ASCII (TL,BL,TR,BR 4 瓦片, 列优先 H2, LSB-first)"""
    tl = blk[0:8]; bl = blk[8:16]; tr = blk[16:24]; br = blk[24:32]
    rows = []
    for r in range(8):
        left = tl[r] | (bl[r] << 8)
        right = tr[r] | (br[r] << 8)
        s = ''
        for x in range(16):
            v = (left >> x) & 1 if x < 8 else (right >> (x - 8)) & 1
            s += '#' if v else '.'
        rows.append(s)
    return rows


def render8(blk):
    rows = []
    for r in range(8):
        s = ''
        for x in range(8):
            s += '#' if (blk[r] >> x) & 1 else '.'
        rows.append(s)
    return rows


KNOWN = {
    '请': [0x3FA10, 0x83370], '输': [0x3FA30, 0x96650], '入': [0x3FAF0, 0x84390],
    '你': [0x3FB10, 0x88510], '的': [0x3FB30, 0x82930], '记': [0x3FB50, 0x84350],
    '录': [0x3FB70, 0x84730], '码': [0x3FB90],
}

P('===== A. $BE00-$BFFF(r7=27) = 文件 0x37E00-0x37FFF, 512B, 16 条 32B 记录 =====')
P('   (帧8 -> BG 瓦片 0x0C00-0x0FFF; 帧10-11 -> 精灵瓦片 0x1C00-0x1DFF)')
P('')
base = 0x37E00
for i in range(0, 512, 32):
    blk = prg[base + i:base + i + 32]
    P('--- 记录 %d  f=%05X (CPU $BE%02X, r7=27)  hex=%s' % (
        i // 32, base + i + 0x10, i, blk.hex(' ')))
    if any(blk):
        for r in render32(blk):
            P('     ' + r)
    P('')

P('===== B. 0x37E00 区 16 条记录 vs 已知组1/组2 32B 记录 (逐字节) =====')
hit = 0
for i in range(0, 512, 32):
    blk = prg[base + i:base + i + 32]
    for name, offs in KNOWN.items():
        for o in offs:
            if blk == prg[o:o + 32]:
                P('  *** 记录%02d (f=%05X) == %s @ %05X  [完全一致]' % (i // 32, base + i + 0x10, name, o))
                hit += 1
if hit == 0:
    P('  >>> 0x37E00 区 16 条记录与「已知 8 字组1/组2」零完全匹配')
P('')

P('===== C. 0x37E00 区 逐 8B 瓦片 vs 已知记录的瓦片 =====')
for i in range(0, 512, 8):
    t = prg[base + i:base + i + 8]
    if not any(t):
        continue
    for name, offs in KNOWN.items():
        for o in offs:
            ref = prg[o:o + 32]
            for j in range(0, 32, 8):
                if ref[j:j + 8] == t:
                    P('  瓦片 f=%05X(+%03X) == %s@%05X 的 %s 瓦片' % (
                        base + i + 0x10, i, name, o,
                        ['TL', 'BL', 'TR', 'BR'][j // 8]))
P('')

P('===== D. 组1/组2 记录 & 0x37E00 记录在全 PRG 的副本 =====')


def copies(b):
    hits = []
    st = 0
    while True:
        p = prg.find(b, st)
        if p < 0:
            break
        hits.append(p + 0x10)
        st = p + 1
    return hits


for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        if not any(ref):
            continue
        P('  %s @%05X 副本%d: %s' % (name, o, len(copies(ref)),
                                    ' '.join('%05X' % h for h in copies(ref)[:16])))
P('')
for i in range(0, 512, 32):
    blk = prg[base + i:base + i + 32]
    if not any(blk):
        continue
    P('  0x37E00 记录%02d(f=%05X) 副本%d: %s' % (
        i // 32, base + i + 0x10, len(copies(blk)),
        ' '.join('%05X' % h for h in copies(blk)[:16])))

P('')
P('===== E. 数字字形: CHR 瓦片 0x00-0x0F (帧5 上传源 0x37210+0x00..0x78) =====')
P('  线性流: tile i <- f=0x37210 + i*8  (CPU $B200+i*8, r7=27)')
for i in range(0, 16):
    f = 0x37210 + i * 8
    blk = prg[f:f + 8]
    P('--- CHR tile 0x%02X  f=%05X  hex=%s' % (i, f + 0x10, blk.hex(' ')))
    for r in render8(blk):
        P('     ' + r)

P('')
P('===== F. 帧5 起 0x37210-0x37E00 (即 tile 0x00-0xBF) 是否含 32B 汉字记录 =====')
P('  该区 = %d B = %d 瓦片' % (0x37E00 - 0x37210, (0x37E00 - 0x37210) // 8))

open(os.path.join(HERE, 'title_font_records.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('\n'.join(OUT[:40]))
print('...[full] -> title_font_records.txt  (%d lines)' % len(OUT))