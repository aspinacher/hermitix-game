#!/usr/bin/env python3
"""CL-222: 1bpp metatile-coherence scan for the world-map CHR page.

Key observation CL-222 (from the tile table + static grid):
  the world map references only 103 distinct CHR tile INDICES, all within 0..110.
That fits EXACTLY a 128-tile page - and $DF93 (CL-220, byte-level) uploads
exactly 128 tiles in MODE 1 = 1bpp. So the world map BG probably uses a 1bpp
page, and the earlier 2bpp scans could not have found it.

The earlier $DF93 rendering (bank $0E / CPU $9400) was judged by Codex to be a
kana/digit FONT page, so either the offset or the mode is wrong. This script
therefore scans EVERY 8-byte-aligned 1bpp page in PRG with the metatile seam
coherence metric (the discriminator that worked: 4x separation vs null).

Metric (per CL-220 discipline: per-pixel, blank-filtered, with a null control):
  for each metatile the world map uses, the four referenced CHR tiles are placed
  TL(0,0) BL(0,8) TR(8,0) BR(8,8); the horizontal seam (TL right column vs TR
  left column) and vertical seam (TL bottom row vs BL top row) must agree on
  non-background pixels.

1bpp page: tile i = 8 bytes at base + i*8; plane0 = those bytes, plane1 = 0.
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
OUT = ROOT / ".tmp" / "world-chr-1bpp"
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

SAMPLE = records[::4]
print("scan sample: %d records (full set used for final verification)" % len(SAMPLE))


def tile_pixels(d8):
    out = []
    for r in range(8):
        b = d8[r] if r < len(d8) else 0
        out.append([(b >> (7 - c)) & 1 for c in range(8)])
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


rnd = random.Random(2024)
nulls = []
for _ in range(40):
    page = [bytes(rnd.getrandbits(8) for _ in range(8)) for _ in range(128)]
    c, ha, ht, va, vt = coherence(page, SAMPLE)
    nulls.append(c)
nulls.sort()
print("NULL (random 1bpp pages): coherence p50=%.4f p90=%.4f max=%.4f"
      % (nulls[len(nulls) // 2], nulls[int(len(nulls) * 0.9)], nulls[-1]))
print()

res = []
N = 128
for off in range(0, len(PRG) - 8 * N + 1, 8):
    page = [PRG[off + i * 8:off + i * 8 + 8] for i in range(N)]
    c, ha, ht, va, vt = coherence(page, SAMPLE)
    if ht + vt == 0:
        continue
    res.append((c, off, ha, ht, va, vt))
res.sort(reverse=True)
print("scanned %d 1bpp page offsets; top 15:" % len(res))
for r in res[:15]:
    c, off, ha, ht, va, vt = r
    flag = "  <== beats null" if c > nulls[int(len(nulls) * 0.9)] else ""
    print("   coherence=%.4f (h %d/%d, v %d/%d)  off=0x%06X bank=0x%02X cpu=0x%04X%s"
          % (c, ha, ht, va, vt, off, off // 0x2000, 0x8000 + (off % 0x2000), flag))

print()
print("=== full-set verification of the top 8 ===")
for r in res[:8]:
    c, off, ha, ht, va, vt = r
    page = [PRG[off + i * 8:off + i * 8 + 8] for i in range(N)]
    fc, fha, fht, fva, fvt = coherence(page, records)
    print("   off=0x%06X bank=0x%02X cpu=0x%04X  sample=%.4f  FULL=%.4f"
          % (off, off // 0x2000, 0x8000 + (off % 0x2000), c, fc))


def sheet(page, path, cols=16):
    rows = (len(page) + cols - 1) // cols
    img = Image.new("RGB", (cols * 8, rows * 8), (0, 0, 0))
    px = img.load()
    pal = [(0, 0, 0), (204, 210, 120)]
    for i, data in enumerate(page):
        ox = (i % cols) * 8
        oy = (i // cols) * 8
        for r in range(8):
            for c in range(8):
                bit = 7 - c
                pi = (data[r] >> bit) & 1
                px[ox + c, oy + r] = pal[pi]
    img = img.resize((img.width * 6, img.height * 6), Image.NEAREST)
    img.save(path)
    return path


for rank, r in enumerate(res[:3]):
    off = r[1]
    page = [PRG[off + i * 8:off + i * 8 + 8] for i in range(N)]
    print("  sheet -> %s" % sheet(page, OUT / ("b1-%d-%06X.png" % (rank, off))).name)
