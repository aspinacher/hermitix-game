# -*- coding: utf-8 -*-
# U-05 step5: 运行时仪表——hook $C000 文本渲染例程，抓记录索引/指针/字形流
import sys, glob, json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
nes = NES(raw, trace=False)

BP_IDX = 0xC00F     # LDA #$36 (A = 记录索引, Y = 索引)
BP_GLYPH = 0xC04E   # LDA ($F3),Y (汉字字形)
BP_LATIN = 0xC024   # LDA ($F3),Y (8x8 拉丁)
BP_FONT = 0xC035    # LDA ($F3),Y +$15 字体选择位

rec_idx = []      # (frame, Y, idx)
glyphs = []       # (frame, Y, F3, F4, r6, r7, AA, A9)
fonts = []
latins = []
snap = {}

orig_step = nes.step
def step2():
    pc = nes.pc
    if pc == BP_IDX:
        rec_idx.append((nes.frame, nes.y, nes.a))
    elif pc == BP_GLYPH:
        glyphs.append((nes.frame, nes.y, nes.ram[0xF3], nes.ram[0xF4], nes.r[6], nes.r[7],
                       nes.ram[0xAA], nes.ram[0xA9]))
    elif pc == BP_FONT:
        fonts.append((nes.frame, nes.y, nes.ram[0xF3], nes.ram[0xF4], nes.r[6], nes.r[7], nes.ram[0xAA]))
    elif pc == BP_LATIN:
        latins.append((nes.frame, nes.y, nes.ram[0xF3], nes.ram[0xF4], nes.r[6], nes.r[7], nes.ram[0xAA]))
    if nes.frame in (30, 60, 120, 200, 300) and nes.y == 0 and pc == BP_IDX:
        if nes.frame not in snap:
            snap[nes.frame] = list(nes.ram[0x6621:0x6621+0x100])
    orig_step()
nes.step = step2

N = int(sys.argv[1]) if len(sys.argv) > 1 else 240
ok = nes.run_frames(N)
print('run ok=%s frame=%d' % (ok, nes.frame))
print('rec_idx calls=%d glyph=%d font=%d latin=%d' % (len(rec_idx), len(glyphs), len(fonts), len(latins)))

print()
print('=== 前 40 次记录索引 ===')
for t in rec_idx[:40]: print('  f%-4d Y=%3d idx=%3d' % t)

print()
print('=== 不同 (F3,F4,r6,r7,AA) 组合 ===')
from collections import Counter
c = Counter((g[2], g[3], g[4], g[5], g[6]) for g in glyphs)
for k, v in c.most_common(20):
    print('  ptr=$%02X%02X  $8000=page%d  $A000=page%d  $AA=%d   count=%d' % (k[1], k[0], k[2], k[3], k[4], v))

print()
print('=== 字形渲染抽样 (frame, Y, A9) ===')
for g in glyphs[:30]: print('  f%-4d Y=%3d A9=%3d' % (g[0], g[1], g[7]))
print('  ...')
for g in glyphs[-10:]: print('  f%-4d Y=%3d A9=%3d' % (g[0], g[1], g[7]))

if snap:
    fr = sorted(snap)[0]
    print()
    print('=== WRAM $6621 表 @frame %d (前 64) ===' % fr)
    tbl = snap[fr]
    print(' '.join('%02X' % b for b in tbl[:64]))

# 把每条实际用到的记录 dump 出来
print()
print('=== 实际记录内容（按帧顺序去重） ===')
seen = set()
out = []
for f, y, lo, hi, r6, r7, aa in glyphs:
    key = (lo, hi, r6, r7)
    if key in seen: continue
    seen.add(key)
    ptr = lo | (hi << 8)
    foff = nes.prg_off(ptr) if 0xA000 <= ptr < 0xC000 else None
    b = nes.prg[foff:foff+0x30] if foff is not None else b''
    out.append((f, y, ptr, r6, r7, foff, list(b[:0x20])))
    print('f%-4d Y=%3d ptr=$%04X (page r6=%d r7=%d) foff=0x%05X' % (f, y, ptr, r6, r7, foff or -1))
    print('   %s' % ' '.join('%02X' % x for x in b[:0x20]))
json.dump({'rec_idx': rec_idx[:200], 'glyphs': glyphs[:400], 'snap': {str(k): v for k, v in snap.items()}},
          open('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/run1.json', 'w'))