#!/usr/bin/env python3
"""CL-222: find the world-map CHR page by METATILE COMPLEMENTARITY.

Two brute-force rounds failed (Codex rejected both): the top candidates were
the kana font page and the Chinese font page. Generic terrain heuristics keep
landing on font pages.

Codex gave the right discriminator:
  neighbouring 2x2 tiles whose edges complement each other into a 16x16 pattern.

We now have EXACTLY that structure: research/tunshi-fc/data tile-table.csv
gives, for every metatile index, the four CHR tile indices in the order
TL,BL,TR,BR. The world map is drawn from 16x16 metatiles, so the CHR page
must satisfy: for the metatiles the world map actually uses, the four referenced
CHR tiles placed as TL(0,0) BL(0,8) TR(8,0) BR(8,8) form a coherent 16x16
image.

We do not know the index->page offset, so we SEARCH the offset: for each
candidate page base B in PRG (16-byte aligned), tile index i is read from
page[B + i*16]. We score a page by the metatile coherence of the world-map
ACTUAL metatile set, against a null control (the same metatiles read from a
random page).

Metric (per-pixel, blank-filtered, per CL-220):
  the horizontal seam (TL right column vs TR left column) and the vertical seam
  (TL bottom row vs BL top row) must agree on non-background pixels.
A font page has no such structure; a terrain page does.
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
                rec = WORLD.unit_quads(d, f, uc, ur)
                used.add((group,) + rec)
print("distinct metatile records used by the world map: %d" % len(used))

chr_used = set()
for g, tl, bl, tr, br in used:
    chr_used.update((tl, bl, tr, br))
print("distinct CHR indices referenced: %d (range %d..%d)"
      % (len(chr_used), min(chr_used), max(chr_used)))
print()


def tile_pixels(data16):
    out = []
    for r in range(8):
        lo = data16[r] if r < len(data16) else 0
        hi = data16[r + 8] if r + 8 < len(data16) else 0
        line = []
        for c in range(8):
            bit = 7 - c
            line.append(((lo >> bit) & 1) | (((hi >> bit) & 1) << 1))
        out.append(line)
    return out


def coherence(page, records):
    ha = ht = va = vt = 0
    for tl, bl, tr, br in records:
        if max(tl, bl, tr, br) >= len(page):
            continue
        T = tile_pixels(page[tl])
        B = tile_pixels(page[bl])
        R = tile_pixels(page[tr])
        for r in range(8):
            a = T[r][7]
            b = R[r][0]
            if a or b:
                ht += 1
                if a == b:
                    ha += 1
        for c in range(8):
            a = T[7][c]
            b = B[0][c]
            if a or b:
                vt += 1
                if a == b:
                    va += 1
    return ha, ht, va, vt


records = [(tl, bl, tr, br) for (g, tl, bl, tr, br) in sorted(used)]
print("scoring %d distinct metatile records" % len(records))
print()

rnd = random.Random(99)
nulls = []
for _ in range(40):
    page = [bytes(rnd.getrandbits(8) for _ in range(16)) for _ in range(256)]
    ha, ht, va, vt = coherence(page, records)
    nulls.append(((ha + va) / float(ht + vt)) if (ht + vt) else 0.0)
nulls.sort()
print("NULL (random pages): coherence p50=%.4f p90=%.4f max=%.4f"
      % (nulls[len(nulls) // 2], nulls[int(len(nulls) * 0.9)], nulls[-1]))
print()

res = []
for off in range(0, len(PRG) - 16 * 256 + 1, 16):
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(256)]
    ha, ht, va, vt = coherence(page, records)
    if ht + vt == 0:
        continue
    c = (ha + va) / float(ht + vt)
    res.append((c, off, ha, ht, va, vt))
res.sort(reverse=True)
print("scanned %d page offsets; top 12 by metatile seam coherence:" % len(res))
for r in res[:12]:
    c, off, ha, ht, va, vt = r
    flag = "  <== beats null" if c > nulls[int(len(nulls) * 0.9)] else ""
    print("   coherence=%.4f (h %d/%d, v %d/%d)  off=0x%06X bank=0x%02X cpu=0x%04X%s"
          % (c, ha, ht, va, vt, off, off // 0x2000, 0x8000 + (off % 0x2000), flag))


def sheet(page, path, cols=16):
    rows = (len(page) + cols - 1) // cols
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
    img = img.resize((img.width * 4, img.height * 4), Image.NEAREST)
    img.save(path)
    return path


for rank, r in enumerate(res[:3]):
    off = r[1]
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(256)]
    print("  sheet -> %s" % sheet(page, OUT / ("meta-%d-%06X.png" % (rank, off))).name)
