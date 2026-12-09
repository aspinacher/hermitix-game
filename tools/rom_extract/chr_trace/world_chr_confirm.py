#!/usr/bin/env python3
"""CL-222: confirm the world-map CHR page candidate at PRG 0x05F510.

Codex judgement of the metatile-coherence search (coherence 0.8349 vs null p90
0.2147, a 4x separation, all top hits in bank $2F CPU $9440-$9590):
  "图1 (0x05F510) 中图形区恰好占满约前 40%（约 6/16 行），与『103 tiles / 256
   ≈ 40.2%』高度吻合" ; 图1 约 60% 概率其顶部 ~40% 就是那 103 个地形 tile
  （树冠圆块、田块菱形、水面波纹、箭头标记俱全）。
  建议：单独提取 0x05F510 起的 824 字节（103 tiles）再看一遍。

This script does exactly that, and ALSO tests the sharpest remaining question:
is the offset right? If 0x05F510 is the page base, then metatile seam coherence
must PEAK there and drop off for +-1 tile offsets (a misaligned base shifts
the quadrants and destroys the seams). We therefore scan the neighbourhood and
report the peak profile.
"""
import importlib.util
import random
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
OUT = ROOT / ".tmp" / "world-chr-meta"
OUT.mkdir(parents=True, exist_ok=True)

raw = ROM.read_bytes()
PRG = raw[0x10:]
WORLD = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

used = set()
for d in range(NCOL):
    group = 0 if d < 80 else 7
    for f in range(NROW):
        for uc in range(8):
            for ur in range(8):
                used.add((group,) + WORLD.unit_quads(d, f, uc, ur))
records = [(tl, bl, tr, br) for (g, tl, bl, tr, br) in sorted(used)]
print("metatile records: %d" % len(records))


def tile_pixels(d16):
    out = []
    for r in range(8):
        lo = d16[r] if r < len(d16) else 0
        hi = d16[r + 8] if r + 8 < len(d16) else 0
        out.append([((lo >> (7 - c)) & 1) | (((hi >> (7 - c)) & 1) << 1) for c in range(8)])
    return out


def coherence(page, recs):
    ha = ht = va = vt = 0
    for tl, bl, tr, br in recs:
        if max(tl, bl, tr, br) >= len(page):
            continue
        T = tile_pixels(page[tl])
        B = tile_pixels(page[bl])
        R = tile_pixels(page[tr])
        for r in range(8):
            a, b = T[r][7], R[r][0]
            if a or b:
                ht += 1
                if a == b:
                    ha += 1
        for c in range(8):
            a, b = T[7][c], B[0][c]
            if a or b:
                vt += 1
                if a == b:
                    va += 1
    return (ha + va) / float(ht + vt) if (ht + vt) else 0.0, ha, ht, va, vt


BASE = 0x05F510
print()
print("=== peak profile around PRG 0x%06X (16-byte steps) ===" % BASE)
best = None
for delta in range(-256, 257, 16):
    off = BASE + delta
    if off < 0 or off + 16 * 256 > len(PRG):
        continue
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(256)]
    c, ha, ht, va, vt = coherence(page, records)
    mark = ""
    if off == BASE:
        mark = "   <== BASE (Codex pick)"
    if best is None or c > best[0]:
        best = (c, off)
    print("  off=0x%06X (delta %+5d) coherence=%.4f%s" % (off, delta, c, mark))
print()
print("peak in window: coherence=%.4f at off=0x%06X (delta %+d from BASE)"
      % (best[0], best[1], best[1] - BASE))

print()
print("=== the 103-tile extract Codex asked for ===")
N = 103
for label, off in (("base", BASE), ("peak", best[1])):
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(N)]
    cols = 16
    rows = (N + cols - 1) // cols
    img = Image.new("RGB", (cols * 8, rows * 8), (0, 0, 0))
    px = img.load()
    pal = [(0, 0, 0), (0, 30, 116), (8, 58, 0), (204, 210, 120)]
    for i, data in enumerate(page):
        ox = (i % cols) * 8
        oy = (i // cols) * 8
        for r in range(8):
            for c in range(8):
                bit = 7 - c
                pi = ((data[r] >> bit) & 1) | (((data[r + 8] >> bit) & 1) << 1)
                px[ox + c, oy + r] = pal[pi]
    img = img.resize((img.width * 6, img.height * 6), Image.NEAREST)
    p = OUT / ("extract103-%s-%06X.png" % (label, off))
    img.save(p)
    print("  %s: off=0x%06X -> %s (%dx%d)" % (label, off, p.name, img.width, img.height))
