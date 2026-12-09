#!/usr/bin/env python3
"""CL-222: brute-force search for the world-map terrain CHR page in the ROM.

We now know (CL-222):
  * the tile table gives each 16x16 metatile as four CHR-RAM tile indices in the
    order TL,BL,TR,BR;
  * 217 distinct indices are used, spanning 0..218 - a contiguous 256-tile page;
  * the CHR page itself is NOT in any of the 5 candidates Codex already rejected
    (kana font library / title screen / noise).

So the world-map CHR page is a 2bpp 256-tile block (4096 bytes) somewhere in PRG
(or possibly 1bpp 2048 bytes). Strategy: scan every 2bpp-aligned candidate in
PRG and score it with the ONE objective, source-independent criterion we have:

  TERRAIN COHERENCE: a real terrain CHR page has many tiles that share edge
  pixels with their neighbours in the metatile arrangement (the world map is
  drawn from these), and - crucially - the page must contain the tiles the
  tile table references. But we do not know the mapping from index -> source
  offset, so we instead score a page by INTERNAL structure:

  A. diversity: number of distinct 16-byte tiles (a blank/constant page has 1);
  B. ink ratio: fraction of non-zero pixels (a real page has 5-60%; an empty
     page 0%; a random page ~50%);
  C. plane balance: for 2bpp, the two bit planes should both carry structure
     (a page that is effectively 1bpp in both halves suggests a wrong stride);
  D. row-run structure: real tiles have long horizontal runs of equal colour;
     random data does not.

We then verify the top candidates by rendering a contact sheet for Codex to
judge. This is a SEARCH, not a proof - the winner still needs Codex judgement.
"""
import colorsys
import random
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
OUT = ROOT / ".tmp" / "world-chr-search"
OUT.mkdir(parents=True, exist_ok=True)

raw = ROM.read_bytes()
PRG = raw[0x10:]
print("PRG bytes: %d (%d banks)" % (len(PRG), len(PRG) // 0x2000))

NES_PAL = [
    (84, 84, 84), (0, 30, 116), (8, 16, 144), (48, 0, 136), (68, 0, 100), (92, 0, 48), (84, 4, 0), (60, 24, 0),
    (32, 42, 0), (8, 58, 0), (0, 64, 0), (0, 60, 0), (0, 50, 60), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (152, 150, 152), (8, 76, 196), (48, 50, 236), (92, 30, 228), (136, 20, 176), (160, 20, 100), (152, 34, 32), (120, 60, 0),
    (84, 90, 0), (40, 114, 0), (8, 124, 0), (0, 118, 40), (0, 102, 120), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (76, 154, 236), (120, 124, 236), (176, 98, 236), (228, 84, 236), (236, 88, 180), (236, 106, 100), (212, 136, 32),
    (160, 170, 0), (116, 196, 0), (76, 208, 32), (56, 204, 108), (56, 180, 204), (60, 60, 60), (0, 0, 0), (0, 0, 0),
]
PAL = [NES_PAL[0x0D], NES_PAL[0x01], NES_PAL[0x0A], NES_PAL[0x02]]


def tile_stats(data16):
    """(ink, diversity, runs) for one 16-byte 2bpp tile."""
    ink = 0
    runs = 0
    prev = None
    for r in range(8):
        lo = data16[r]
        hi = data16[r + 8]
        line = []
        for c in range(8):
            bit = 7 - c
            pi = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
            line.append(pi)
            if pi:
                ink += 1
        for i in range(1, 8):
            if line[i] != line[i - 1]:
                runs += 1
    return ink, runs


def score_page(page):
    """page = list of 16-byte tiles."""
    n = len(page)
    distinct = len(set(page))
    inks = []
    runs = []
    for t in page:
        i, rr = tile_stats(t)
        inks.append(i)
        runs.append(rr)
    nonzero = sum(1 for i in inks if i)
    ink_ratio = sum(inks) / float(n * 64)
    avg_runs = sum(runs) / float(n)
    # null: random 16-byte blocks from the same PRG have their own baseline
    return distinct, nonzero, ink_ratio, avg_runs


def scan(page_size, count, label):
    """Scan every offset where a full page fits, aligned to 16 bytes."""
    results = []
    stride = 16
    for off in range(0, len(PRG) - page_size + 1, stride):
        page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(count)]
        distinct, nonzero, ink_ratio, avg_runs = score_page(page)
        if distinct < count * 0.25:
            continue
        if ink_ratio < 0.02 or ink_ratio > 0.75:
            continue
        results.append((distinct, nonzero, ink_ratio, avg_runs, off))
    results.sort(key=lambda kv: (-kv[3], -kv[1]))
    print("%s: candidates=%d  top:" % (label, len(results)))
    for r in results[:8]:
        print("   distinct=%3d nonzero=%3d ink=%.3f runs=%.2f  prg_off=0x%06X bank=0x%02X cpu=0x%04X"
              % (r[0], r[1], r[2], r[3], r[4], r[4] // 0x2000, 0x8000 + (r[4] % 0x2000)))
    return results


res256 = scan(16 * 256, 256, "2bpp x256")
print()
res128 = scan(16 * 128, 128, "2bpp x128")
print()


def sheet(page, path, cols=16):
    rows = (len(page) + cols - 1) // cols
    img = Image.new("RGB", (cols * 8, rows * 8), (0, 0, 0))
    px = img.load()
    for i, data in enumerate(page):
        ox = (i % cols) * 8
        oy = (i // cols) * 8
        for r in range(8):
            lo = data[r]
            hi = data[r + 8]
            for c in range(8):
                bit = 7 - c
                pi = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
                px[ox + c, oy + r] = PAL[pi]
    img = img.resize((img.width * 4, img.height * 4), Image.NEAREST)
    img.save(path)
    return path


for rank, r in enumerate(res256[:3]):
    off = r[4]
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(256)]
    p = sheet(page, OUT / ("cand256-%d-off%06X.png" % (rank, off)))
    print("  sheet -> %s" % p.name)
for rank, r in enumerate(res128[:2]):
    off = r[4]
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(128)]
    p = sheet(page, OUT / ("cand128-%d-off%06X.png" % (rank, off)))
    print("  sheet -> %s" % p.name)
