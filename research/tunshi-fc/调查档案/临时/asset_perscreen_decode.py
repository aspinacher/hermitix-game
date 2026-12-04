#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_perscreen_decode.py — 解析按屏上传器(writer_pc=5343)的12段, 按 dest 还原 CHR-RAM 并出 PNG。"""
import os, re, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import render
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/素材库/boot-chr'
raw = open(ROM, 'rb').read()
trace = open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/dmp_font3/upload-ft.txt').read()

# 抓 writer_pc=5343 的每段 (dest_lo, src_lo, bytes)
segs = []
for m in re.finditer(r'dest 0x([0-9A-F]+)-0x[0-9A-F]+  src file 0x([0-9A-F]+)-0x[0-9A-F]+  bytes=(\d+)  writer_pc=5343', trace):
    segs.append((int(m.group(1),16), int(m.group(2),16), int(m.group(3))))
print('5343 segments=%d total_bytes=%d' % (len(segs), sum(s[2] for s in segs)))
print(' dest range: 0x%04X - 0x%04X' % (min(s[0] for s in segs), max(s[0] for s in segs)))
print(' src(s) :', sorted(set(s[1] for s in segs))[:6], '... n_unique_src=%d' % len(set(s[1] for s in segs)))

# 在一块 0x800-0xC00 的 CHR 画布上, 把每段 plane0 贴到真实瓦片行, plane1=保持0
dests = sorted(set(s[0] for s in segs))
lo = min(dests); hi = max(dests)+8
canvas = bytearray(0x2000)   # 全 CHR 空间, dest $1100-$11B7 在内
for (d, s, n) in segs:
    for k in range(n):
        canvas[d+k] = raw[s+k]
def tp(off1, r):
    lo_ = canvas[off1 + r]
    return [((lo_>>c)&1) for c in range(7,-1,-1)]
# 只渲染涉及的瓦片: $1100-$11BF (每16字节一瓦片, 取 plane1=0 → 1/2灰度)
tiles = sorted(set(s[0] & ~0xF for s in segs))
SCALE=6; cols=6; rws=(len(tiles)+cols-1)//cols
W,H = cols*8*SCALE, rws*8*SCALE
G2=[bytes((255,255,255)),bytes((0,0,0))]   # pixel0=白底, pixel1=黑笔画
dst=bytearray(W*H*3)
for i,toff in enumerate(tiles):
    ox=(i%cols)*8*SCALE; oy=(i//cols)*8*SCALE
    for r in range(8):
        row=tp(toff, r)
        for c in range(8):
            rgb=G2[row[c]]
            for yy in range(SCALE):
                for xx in range(SCALE):
                    Wx=((oy+r*SCALE+yy)*W+ox+c*SCALE+xx)*3; dst[Wx:Wx+3]=rgb
render.write_png(os.path.join(OUT,'per_screen_5343_recordcode_tiles.png'),W,H,dst)
print('wrote per_screen_5343_recordcode_tiles.png %dx%d tiles=%d'%(W,H,len(tiles)))
print('tile offsets:', [hex(t) for t in tiles])