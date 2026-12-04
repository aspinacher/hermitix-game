#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_recordcode2.py — 越过标题屏进入记录码界面, 逐 PC 记录 0x1D400 字库上传的数字字形源
(只读 ROM; 只落 txt/csv/png 到本目录)

按键序列: '60:8:5,120:8:5' (实证可越过 PUSH START BUTTON 并触发 $C643 上传 0x1D400 字库)
"""
import os, sys, csv, collections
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

FRAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 400
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else '60:8:5,120:8:5'

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)


nes = NES(raw, fixed_mode='A', trace=False)
ST = {'frame': 0, 'pc': 0, 'cur': [], 'last': [], 'in_fetch': False}
_read, _fetch, _ppu_write, _step = nes.read, nes.fetch, nes.ppu_write, nes.step
CHR = []
PREADS = []


def rd(a):
    v = _read(a)
    if a >= 0x8000 and not ST['in_fetch']:
        r = {'frame': ST['frame'], 'pc': ST['pc'], 'addr': a, 'val': v,
             'r6': nes.r[6], 'r7': nes.r[7],
             'poff': nes.prg_off(a), 'foff': nes.prg_off(a) + 0x10}
        ST['cur'].append(r)
        PREADS.append(r)
    return v


def ft():
    ST['in_fetch'] = True
    try:
        return _fetch()
    finally:
        ST['in_fetch'] = False


def pw(addr, val):
    r = addr & 7
    if r == 7:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            src = ST['last']
            CHR.append({'frame': ST['frame'], 'pc': ST['pc'], 'ppu': a, 'val': val & 0xFF,
                        'kind': 'DATA' if src else 'FILL',
                        'src_pc': src[0]['pc'] if src else None,
                        'src_addr': src[0]['addr'] if src else None,
                        'src_poff': src[0]['poff'] if src else None,
                        'src_foff': src[0]['foff'] if src else None,
                        'r6': nes.r[6], 'r7': nes.r[7]})
        ST['last'] = []
    return _ppu_write(addr, val)


def sp():
    ST['pc'] = nes.pc
    ST['cur'] = []
    _step()
    ST['last'] = ST['cur']


nes.read = rd
nes.fetch = ft
nes.ppu_write = pw
nes.step = sp
nes.btn_script = parse_script(SCRIPT)


def on_frame(n):
    ST['frame'] = n.frame


nes.run_frames(FRAMES, on_frame=on_frame)

P('[run] frames=%d script=%s halt=%s CHR写=%d PRG读=%d' % (
    FRAMES, SCRIPT, nes.halt_reason or '-', len(CHR), len(PREADS)))
P('[state] ctrl=%02X mask=%02X scroll=(%d,%d) mirror_v=%s' % (
    nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y, nes.mirror_vertical))

# ---------- CSV ----------
with open(os.path.join(HERE, 'title_font_rc_upload.csv'), 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'writer_pc', 'ppu_addr', 'val', 'kind',
                'src_pc', 'src_addr', 'src_prg_off', 'src_file_off', 'r6', 'r7'])
    for c in CHR:
        w.writerow([c['frame'], '%04X' % c['pc'], '%04X' % c['ppu'], '%02X' % c['val'],
                    c['kind'],
                    '%04X' % c['src_pc'] if c['src_pc'] is not None else '',
                    '%04X' % c['src_addr'] if c['src_addr'] is not None else '',
                    '%05X' % c['src_poff'] if c['src_poff'] is not None else '',
                    '%05X' % c['src_foff'] if c['src_foff'] is not None else '',
                    c['r6'], c['r7']])

# ---------- 分帧统计 ----------
P('')
P('===== CHR 写分帧 =====')
cf = collections.Counter(c['frame'] for c in CHR)
for f in sorted(cf):
    P('  帧%-4d n=%-5d' % (f, cf[f]))

P('')
P('===== 帧>=100 的 CHR 写: 按 (帧, writerPC) -> PRG 源区间 =====')
agg = collections.defaultdict(list)
for c in CHR:
    if c['frame'] < 100:
        continue
    agg[(c['frame'], c['pc'], c['kind'])].append((c['ppu'], c['src_poff']))
for k in sorted(agg):
    v = agg[k]
    srcs = [s for p, s in v if s is not None]
    P('  帧%-4d writerPC=%04X kind=%-4s n=%-5d ppu=%04X-%04X  src=%s' % (
        k[0], k[1], k[2], len(v), min(p for p, s in v), max(p for p, s in v),
        ('%05X-%05X' % (min(srcs), max(srcs))) if srcs else '-'))

# ---------- 逐字符上传流 (帧120 起, 每 16B 一记录) ----------
P('')
P('===== 帧120起 CHR 写逐字节 (ppu>=0x1000) — 每 16B 一组 =====')
grp = collections.OrderedDict()
for c in CHR:
    if c['frame'] < 100 or c['ppu'] < 0x1000:
        continue
    key = c['ppu'] & ~0xF
    grp.setdefault(key, []).append(c)
for key in sorted(grp):
    v = grp[key]
    gm = ''.join('%02X' % x['val'] for x in v if not (x['ppu'] & 8))
    gm2 = ''.join('%02X' % x['val'] for x in v if (x['ppu'] & 8))
    s = [x for x in v if x['kind'] == 'DATA']
    P('  ppu=%04X  左8B=%s  右8B=%s  DATA源=%s' % (
        key, gm, gm2,
        ' '.join('%05X(f%04X)' % (x['src_poff'], x['frame']) for x in s) or 'FILL'))

# ---------- tile -> 源 (CHR 0x1000+ 区域) ----------
P('')
P('===== 记录码界面字形: CHR 0x1000+ 瓦片 <- prg 源 (DATA) =====')
t2s = {}
for c in CHR:
    if c['kind'] != 'DATA':
        continue
    t = c['ppu']
    if t not in t2s:
        t2s[t] = (c['frame'], c['src_poff'], c['src_foff'], c['pc'], c['r6'], c['r7'])
for t in sorted(t2s):
    fr, o, fo, pc, r6, r7 = t2s[t]
    P('  chr %04X (NT tile %03X)  f%-4d  <-prg %05X  file %05X  readerPC=%04X r6=%d r7=%d' % (
        t, t // 8, fr, o, fo, pc, r6, r7))

# ---------- 已知数字/ASCII 标注 ----------
P('')
P('===== CHR 0x1000+ 瓦片与 0x1D400 字库逐字节比对 =====')
for i in range(0x60):
    o = 0x1D400 + i * 8
    rb = bytes(prg[o:o + 8])
    for t in sorted(t2s):
        cb = bytes(nes.chrram[t:t + 8])
        if cb == rb:
            P('  chr %04X (NT tile %03X) == 0x1D400 idx %02X (prg %05X / file %05X)' % (
                t, t // 8, i, o, o + 0x10))

# ---------- 末态 NT ----------
P('')
P('===== 记录码界面 NT0 末态 (32x30) =====')
for y in range(30):
    P('  r%02d %s' % (y, ' '.join('%02X' % nes.vram[y * 32 + x] for x in range(32))))
P('===== NT1 末态 =====')
for y in range(30):
    P('  r%02d %s' % (y, ' '.join('%02X' % nes.vram[0x400 + y * 32 + x] for x in range(32))))

# ---------- 渲染 NT 文本 (用 0x1D400 字库索引做 OCR) ----------
LAB = {}
for i in range(0x60):
    o = 0x1D400 + i * 8
    LAB[bytes(prg[o:o + 8])] = ('%02X' % i)
P('')
P('===== NT0 OCR (0x1D400 字库索引; -=零瓦片 .=未知) =====')
for y in range(30):
    line = []
    for x in range(32):
        t = nes.vram[y * 32 + x]
        base = 0x1000 if (nes.ctrl & 0x10) else 0x0000
        b = bytes(nes.chrram[base + t * 8:base + t * 8 + 8])
        if not any(b):
            line.append('-')
        elif b in LAB:
            line.append(LAB[b])
        else:
            line.append('.')
    P('  r%02d %s' % (y, ' '.join(line)))

w, h, px = render.compose_screen(nes, scale=2)
render.write_png(os.path.join(HERE, 'rc2_screen.png'), w, h, px)
w, h, px = render.render_nt(nes, 0, scale=3)
render.write_png(os.path.join(HERE, 'rc2_nt0.png'), w, h, px)
w, h, px = render.chr_tilesheet(nes, scale=2)
render.write_png(os.path.join(HERE, 'rc2_chr.png'), w, h, px)

open(os.path.join(HERE, 'title_font_recordcode2.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
print('[ok] -> title_font_recordcode2.txt (%d lines)' % len(OUT))
print('\n'.join(OUT[:25]))
