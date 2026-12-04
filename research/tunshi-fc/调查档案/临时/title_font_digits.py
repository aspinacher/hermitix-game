#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_digits.py — 数字字形 + 0x37E00 标题块双布局渲染 + 缺口分析 + 长跑检测组1/组2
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
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)


def r8(b):
    return [''.join('#' if (b[i] >> x) & 1 else '.' for x in range(8)) for i in range(8)]


def grid(tl, tr, bl, br, colmajor=True):
    rows = []
    for i in range(8):
        l = (tl[i] << 8) | bl[i] if colmajor else 0
        r = (tr[i] << 8) | br[i] if colmajor else 0
        if not colmajor:
            # row-major: top row = tl,tr ; bottom = bl,br
            top = (tl[i] << 8) | tr[i]
            bot = (bl[i] << 8) | br[i]
            rows.append((''.join('#' if (top >> x) & 1 else '.' for x in range(16)),
                         ''.join('#' if (bot >> x) & 1 else '.' for x in range(16))))
        else:
            rows.append((''.join('#' if (l >> x) & 1 else '.' for x in range(16)),
                         ''.join('#' if (r >> x) & 1 else '.' for x in range(16))))
    return rows


# ---------------------------------------------------------------
P('===== A. 数字字形: CHR 瓦片 0x00-0x0F <- prg 0x37200+i*8 (帧5, r7=27, CPU $B200) =====')
for i in range(16):
    o = 0x37200 + i * 8
    b = prg[o:o + 8]
    P('--- CHR tile 0x%02X  prg=%05X file=%05X  hex=%s' % (i, o, o + 0x10, b.hex(' ')))
    for r in r8(b):
        P('     ' + r)

# ---------------------------------------------------------------
P('')
P('===== B. 0x37E00-0x37FFF (CPU $BE00-$BFFF, r7=27) 16 条 32B 记录, 两种排列渲染 =====')
P('  列优先(H2): TL=+0,BL=+8,TR=+16,BR=+24   行优先(H1): TL=+0,TR=+8,BL=+16,BR=+24')
for i in range(0, 512, 32):
    b = prg[0x37E00 + i:0x37E00 + i + 32]
    P('')
    P('--- 记录%02d prg=%05X file=%05X' % (i // 32, 0x37E00 + i, 0x37E00 + i + 0x10))
    P('    hex: ' + ' '.join(b[j:j + 8].hex(' ') for j in range(0, 32, 8)))
    a = grid(b[0:8], b[16:24], b[8:16], b[24:32], colmajor=True)
    c = grid(b[0:8], b[8:16], b[16:24], b[24:32], colmajor=False)
    P('    列优先(H2)          行优先(H1)')
    for k in range(8):
        P('     %s   %s' % (a[k][0], c[k][0]))
        P('     %s   %s' % (a[k][1], c[k][1]))

# ---------------------------------------------------------------
P('')
P('===== C. PPU 写覆盖缺口 (帧1-20) =====')
import csv
rows = list(csv.DictReader(open(os.path.join(HERE, 'title_font_upload_stream.csv'),
                                encoding='utf-8')))
R = [(int(r['frame']), int(r['ppu_addr'], 16), int(r['src_prg_off'], 16)) for r in rows]
cnt = collections.Counter(f for f, p, o in R)
for f in sorted(cnt):
    P('  帧%-3d 写字节=%-5d' % (f, cnt[f]))
written = set(p for f, p, o in R)
P('  已写 PPU 字节数=%d / 0x0000-0x1DFF 共 7680' % len(written))
miss = [p for p in range(0x0000, 0x1E00) if p not in written]
P('  未写字节数=%d' % len(miss))
if miss:
    # 分块
    segs = []
    s = miss[0]; e = miss[0]
    for p in miss[1:]:
        if p == e + 1:
            e = p
        else:
            segs.append((s, e)); s = p; e = p
    segs.append((s, e))
    P('  缺口段: ' + ', '.join('%04X-%04X' % x for x in segs[:40]))

# 每帧源区间的连续段
P('')
P('===== D. 每帧源 prg 偏移连续段 =====')
for f in sorted(cnt):
    offs = sorted(o for ff, p, o in R if ff == f)
    segs = []
    s = offs[0]; e = offs[0]
    for o in offs[1:]:
        if o == e + 1:
            e = o
        else:
            segs.append((s, e)); s = o; e = o
    segs.append((s, e))
    P('  帧%-3d n=%-5d 段: %s' % (f, cnt[f],
                                 ' '.join('%05X-%05X(%dB)' % (a, b, b - a + 1) for a, b in segs)))

# ---------------------------------------------------------------
P('')
P('===== E. 组1/组2 记录 & 主字库 & 0x37E00 标题块: 全 PRG 副本清单 =====')
KNOWN = {
    '请': [0x3FA10, 0x83370], '输': [0x3FA30, 0x96650], '入': [0x3FAF0, 0x84390],
    '你': [0x3FB10, 0x88510], '的': [0x3FB30, 0x82930], '记': [0x3FB50, 0x84350],
    '录': [0x3FB70, 0x84730], '码': [0x3FB90],
}


def copies(b):
    hits = []
    st = 0
    while True:
        p = prg.find(b, st)
        if p < 0:
            break
        hits.append(p)
        st = p + 1
    return hits


P('  [已知 8 字记录]')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        if not any(ref):
            continue
        P('   %s @prg %05X 副本: %s' % (name, o, ' '.join('%05X' % h for h in copies(ref))))
P('  [0x37E00 标题块 16 条]')
for i in range(0, 512, 32):
    b = prg[0x37E00 + i:0x37E00 + i + 32]
    if not any(b):
        continue
    P('   记录%02d @prg %05X 副本: %s' % (i // 32, 0x37E00 + i,
                                        ' '.join('%05X' % h for h in copies(b)) or '无'))
P('  [0x37E00 标题块整 512B] 副本: %s' %
  (' '.join('%05X' % h for h in copies(prg[0x37E00:0x37E00 + 512])) or '无'))
P('  [0x37200-0x37E00 前段 3584B] 副本: %s' %
  (' '.join('%05X' % h for h in copies(prg[0x37200:0x37200 + 3584])[:10]) or '无'))

open(os.path.join(HERE, 'title_font_digits.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('\n'.join(OUT[:0]) or '')
print('[ok] -> title_font_digits.txt (%d lines)' % len(OUT))
print(''.join(OUT[:60]))