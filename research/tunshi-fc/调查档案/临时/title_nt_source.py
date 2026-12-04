#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_nt_source.py — 标题画面(帧5-12) NT 瓦片 -> CHR -> PRG 源 全链路归属。

回答: 标题画面「吞食天地」LOGO 4 字 / 「三国外传」/ 「PUSH START BUTTON」/「豪华中文版」
各自占哪些 NT 瓦片、这些瓦片的位图来自 prg 哪个偏移、走哪条上传路径。

沿用 title_font_recordcode2.py 的实例级 monkeypatch(trace=False)。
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

FRAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 16
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else ''

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)
    print(s)


nes = NES(raw, fixed_mode='A', trace=False)
ST = {'frame': 0, 'pc': 0, 'cur': [], 'last': [], 'in_fetch': False}
_read, _fetch, _ppu_write, _step = nes.read, nes.fetch, nes.ppu_write, nes.step
CHR = []          # 每次 $2007 写 CHR
NTW = []          # 每次 $2007 写 NT


def ft():
    ST['in_fetch'] = True
    try:
        return _fetch()
    finally:
        ST['in_fetch'] = False


def rd(a):
    v = _read(a)
    if a >= 0x8000 and not ST['in_fetch']:
        ST['cur'].append({'pc': ST['pc'], 'addr': a, 'val': v,
                          'poff': nes.prg_off(a), 'foff': nes.prg_off(a) + 0x10})
    return v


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
        elif a < 0x3F00:
            NTW.append({'frame': ST['frame'], 'pc': ST['pc'], 'ppu': a, 'val': val & 0xFF,
                        'vram': nes.nt_index(a), 'r6': nes.r[6], 'r7': nes.r[7]})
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
nes.run_frames(FRAMES, on_frame=lambda n: ST.__setitem__('frame', n.frame))

P('=== 运行 ===')
P('frames=%d script=%s halt=%s CHR写=%d NT写=%d' % (
    FRAMES, SCRIPT or '-', nes.halt_reason or '-', len(CHR), len(NTW)))

# CHR 瓦片 -> 源归属(NES 瓦片 16B: 前 8B plane1, 后 8B plane2)
P()
P('=== CHR-RAM 非零瓦片 -> PRG 源(标题期帧<=12) ===')
tile2src = {}
for i in range(0, 0x2000, 16):
    blk = bytes(nes.chrram[i:i + 16])
    if not any(blk):
        continue
    t = i // 16
    # 该瓦片 16B 是否由同一 16B 源段写入
    ws = [c for c in CHR if i <= c['ppu'] < i + 16]
    if not ws:
        tile2src[t] = ('(本窗口无写)', 0, 0)
        continue
    fr = sorted(set(c['frame'] for c in ws))
    srcs = [c['src_foff'] for c in ws if c['kind'] == 'DATA']
    pcs = sorted(set(c['src_pc'] for c in ws))
    fills = sum(1 for c in ws if c['kind'] == 'FILL')
    if srcs:
        lo, hi = min(srcs), max(srcs)
        span = '%05X-%05X(%dB)' % (lo, hi, hi - lo + 1)
    else:
        span = 'FILL x%d' % fills
    tile2src[t] = (','.join('%04X' % p for p in pcs) or '-', fr[0], span)
    P('  tile %03X ppu %04X  帧%s  srcPC=%s  源=%s' % (
        t, i, '/'.join(str(x) for x in fr), tile2src[t][0], span))

P()
P('=== 标题 NT0 末态(32x30) 瓦片号 ===')
for y in range(30):
    P('  r%02d %s' % (y, ' '.join('%02X' % nes.vram[y * 32 + x] for x in range(32))))
P()
P('=== NT0 非空格瓦片 -> 其 16B 位图的 PRG 源 ===')
seen = set()
for y in range(30):
    for x in range(32):
        t = nes.vram[y * 32 + x]
        if t in (0x0A, 0x00) and t == 0x0A:
            continue
        if (x, y) in seen:
            continue
        seen.add((x, y))
    # 简化: 按 (行, 起始列) 归组
P('--- 逐行首个非 0A 瓦片及其源 ---')
for y in range(30):
    row = [nes.vram[y * 32 + x] for x in range(32)]
    nz = [(x, t) for x, t in enumerate(row) if t != 0x0A]
    if not nz:
        continue
    x0, t0 = nz[0]
    src = tile2src.get(t0)
    P('  r%02d 首瓦片 x=%02d tile=%02X  源=%s' % (y, x0, t0, src[2] if src else '?'))

P()
P('=== 帧<=12 CHR 写归属汇总 ===')
c = collections.Counter((c['kind'], c['src_pc'], c['r6'], c['r7']) for c in CHR if c['frame'] <= 12)
for k, n in c.most_common(12):
    P('  kind=%s srcPC=%s r6=%d r7=%d : %d 次' % (k[0], ('%04X' % k[1]) if k[1] else '-', k[2], k[3], n))

_w, _h, _rgb = render.compose_screen(nes, 1)
render.write_png(os.path.join(HERE, "title_nt_screen.png"), _w, _h, _rgb)
P()
P('[png] 调查档案/临时/title_nt_screen.png')
open(os.path.join(HERE, 'title_nt_source.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
P('[written] 调查档案/临时/title_nt_source.txt')