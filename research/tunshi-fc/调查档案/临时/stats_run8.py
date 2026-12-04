# -*- coding: utf-8 -*-
# U-05 step15: 运行时 NT 瓦片 → 字形号反查（1bpp plane0 比对）
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
data = raw
FONT = 0x1D810            # 字形表 font1 基址（256 项 × 32B）
# 参考表：每个字形 4 个 8B 组（ROM 序 TL,BL,TR,BR）
ref = {}
for g in range(256):
    b = data[FONT + g*32: FONT + g*32 + 32]
    for k in range(4):
        ref.setdefault(bytes(b[k*8:(k+1)*8]), []).append((g, k))

nes = NES(raw, trace=False)
nes.btn_script = parse_script('150:8:5')
nes.run_frames(400)
PT = 0x1000 if (nes.ctrl & 0x10) else 0x0000

def tile_plane0(t):
    """CHR 瓦片 t 的 plane0 8 字节（2bpp 前 8 字节）"""
    base = PT + t*16
    return bytes(nes.chrram[base:base+8])

def lookup(t):
    p = tile_plane0(t)
    hits = ref.get(p)
    if hits:
        return hits, p
    # 允许 plane0 位在任意位置（8x8 单瓦片同样 8B）
    return None, p

print('=== NT0 文本行反查 ===')
for r in range(5, 26):
    row = list(nes.vram[r*32:(r+1)*32])
    out = []
    for c in range(32):
        t = row[c]
        if t == 0x0A or t == 0x00:
            out.append('   ')
            continue
        h, p = lookup(t)
        if h:
            # 同一 tile 可能对应多个字形，取第一个
            out.append('%02X' % h[0][0])
        else:
            out.append('??')
    print('r%2d tiles: %s' % (r, ' '.join('%02X' % v for v in row)))
    print('    glyph: %s' % ' '.join(out))

print()
print('=== 逐字反查（16x16 成组）: NT0 rows 12-13, 20-21 ===')
def decode_pair(r0, c0):
    tl = nes.vram[r0*32+c0]; tr = nes.vram[r0*32+c0+1]
    bl = nes.vram[(r0+1)*32+c0]; br = nes.vram[(r0+1)*32+c0+1]
    # 字形号 = 各瓦片命中的字形号（应一致）
    ids = []
    for t in (tl, bl, tr, br):
        h, _ = lookup(t)
        ids.append(h[0][0] if h else None)
    return ids, (tl, bl, tr, br)
for (r0, c0, n) in ((12, 10, 4), (20, 11, 10)):
    print('--- rows %d-%d from col %d ---' % (r0, r0+1, c0))
    for i in range(n):
        ids, tiles = decode_pair(r0, c0 + i*2)
        print('  char%d tiles=%s  glyph-ids=%s' % (i, ','.join('%02X' % t for t in tiles), ids))
print()
print('=== 8x8 拉丁行反查 rows 16/18/23 ===')
for r in (16, 18, 23):
    row = list(nes.vram[r*32:(r+1)*32])
    ids = []
    for t in row:
        if t in (0x0A, 0x00): continue
        h, _ = lookup(t)
        ids.append((('%02X' % h[0][0]) if h else '??(%02X)' % t))
    print('r%2d: %s' % (r, ' '.join(ids)))