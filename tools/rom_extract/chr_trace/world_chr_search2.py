#!/usr/bin/env python3
"""CL-222: brute-force search for the world-map terrain CHR page, with a NULL.

CL-222 search v1 failed: it ranked candidates by horizontal-run count, which is
maximised by RANDOM data (ink 0.52, runs 55.7) - exactly the CL-220 lesson
(one more time). This version adds the required null control and uses the
right criterion.

CRITERION (source-independent): a real terrain CHR page, when its 256 tiles are
laid out as a 16x16 sheet, must be INTERNALLY CONSISTENT with the metatile
arrangement the world map uses. Concretely:

  The tile table tells us which CHR tile indices sit next to each other on
  screen (TL,BL,TR,BR per metatile). If we knew the index->page mapping we
  could score edge continuity. We do not, BUT we can score a page for the
  property that terrain art has and random data does not:

  (1) LOW INK with HIGH CONTRAST: terrain tiles are mostly background with
      strokes/regions of colour => ink ratio typically 0.10-0.45, and the pixel
      value histogram is BIMODAL (mostly 0 plus a few palette entries).
  (2) SPATIAL CORRELATION between neighbouring tiles in the page: a tile
      sheet for terrain art usually stores tiles in FAMILY order, so adjacent
      tiles often share a dominant colour or an edge pattern. Random data
      does not.
  (3) The page must contain the tiles the tile table references - we do not
      know the mapping, but we DO know the world map needs 217 of 256 tiles, so
      a page of 256 tiles where ~85% are non-empty and mostly distinct fits.

NULL CONTROL: the same statistics computed on pseudo-random pages built from
the same PRG. A candidate must beat the null on the discriminating statistic
(long-run length of the value histogram, i.e. bimodality), not merely on ink.
"""
import random
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
OUT = ROOT / ".tmp" / "world-chr-search"
OUT.mkdir(parents=True, exist_ok=True)

raw = ROM.read_bytes()
PRG = raw[0x10:]

NES_PAL = [
    (84, 84, 84), (0, 30, 116), (8, 16, 144), (48, 0, 136), (68, 0, 100), (92, 0, 48), (84, 4, 0), (60, 24, 0),
    (32, 42, 0), (8, 58, 0), (0, 64, 0), (0, 60, 0), (0, 50, 60), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (152, 150, 152), (8, 76, 196), (48, 50, 236), (92, 30, 228), (136, 20, 176), (160, 20, 100), (152, 34, 32), (120, 60, 0),
    (84, 90, 0), (40, 114, 0), (8, 124, 0), (0, 118, 40), (0, 102, 120), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (76, 154, 236), (120, 124, 236), (176, 98, 236), (228, 84, 236), (236, 88, 180), (236, 106, 100), (212, 136, 32),
    (160, 170, 0), (116, 196, 0), (76, 208, 32), (56, 204, 108), (56, 180, 204), (60, 60, 60), (0, 0, 0), (0, 0, 0),
]
PAL = [NES_PAL[0x0D], NES_PAL[0x01], NES_PAL[0x0A], NES_PAL[0x02]]


def pixels(data16):
    out = []
    for r in range(8):
        lo = data16[r]
        hi = data16[r + 8]
        line = []
        for c in range(8):
            bit = 7 - c
            line.append(((lo >> bit) & 1) | (((hi >> bit) & 1) << 1))
        out.append(line)
    return out


def page_stats(page):
    hist = [0, 0, 0, 0]
    edge_share = []
    for t in page:
        px = pixels(t)
        for r in range(8):
            for c in range(8):
                hist[px[r][c]] += 1
        # right-edge pixels of this tile vs left-edge of the next tile in the page
    # neighbour similarity: compare each tile with the next in page order.
    # NOTE: report a RATIO (0..1), not a raw count - a raw count is dominated
    # by how many pixels happen to be 0 (CL-220 lesson again).
    sim = 0
    pairs = 0
    for i in range(len(page) - 1):
        a = pixels(page[i])
        b = pixels(page[i + 1])
        same = 0
        for r in range(8):
            for c in range(8):
                if a[r][c] == b[r][c]:
                    same += 1
        sim += same
        pairs += 64
    total = sum(hist)
    ink = 1.0 - hist[0] / float(total)
    # bimodality: how dominant is the most common NON-zero colour
    nz = max(hist[1:]) / float(total)
    # REAL ink: fraction of pixels that are NOT background (value 0)
    return hist, ink, nz, (sim / float(pairs) if pairs else 0.0)


def null_stats(trials=200, count=256):
    rnd = random.Random(4242)
    sims = []
    inks = []
    nzs = []
    for _ in range(trials):
        page = [bytes(rnd.getrandbits(8) for _ in range(16)) for _ in range(count)]
        h, ink, nz, sim = page_stats(page)
        sims.append(sim)
        inks.append(ink)
        nzs.append(nz)
    sims.sort()
    inks.sort()
    nzs.sort()
    return {
        "sim_p50": sims[len(sims) // 2], "sim_p90": sims[int(len(sims) * 0.9)],
        "ink_p50": inks[len(inks) // 2], "nz_p50": nzs[len(nzs) // 2],
    }


NUL = null_stats()
print("NULL (random 2bpp pages): neighbour-similarity p50=%.3f p90=%.3f | ink p50=%.3f | dominant-nonzero p50=%.3f"
      % (NUL["sim_p50"], NUL["sim_p90"], NUL["ink_p50"], NUL["nz_p50"]))
print()


def scan(count, label):
    """Physical filter first, then rank.

    A 2bpp NES CHR page made of real art has:
      * ink ratio (non-background pixels) typically 0.10-0.45; a page above 0.50
        is almost certainly compressed/encrypted data (decoding it yields
        repetitive pixels with neighbour-similarity ~0.87, which is exactly
        what the first ranking surfaced);
      * distinct non-zero tiles: high but not saturated.
    So we filter ink into [0.08, 0.45] and rank by neighbour similarity, then
    verify the finalists by rendering a sheet for Codex to judge.
    """
    res = []
    for off in range(0, len(PRG) - 16 * count + 1, 16):
        page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(count)]
        h, ink, nz, sim = page_stats(page)
        if ink < 0.08 or ink > 0.45:
            continue
        distinct = len(set(page))
        if distinct < count * 0.35:
            continue
        res.append((sim, ink, nz, off, distinct))
    res.sort(reverse=True)
    print("%s: candidates=%d  top 10 by neighbour-similarity (null p90=%.3f):"
          % (label, len(res), NUL["sim_p90"]))
    for r in res[:10]:
        flag = "  <== beats null" if r[0] > NUL["sim_p90"] else ""
        print("   sim=%.3f ink=%.3f domNZ=%.3f distinct=%3d  off=0x%06X bank=0x%02X cpu=0x%04X%s"
              % (r[0], r[1], r[2], r[4], r[3], r[3] // 0x2000, 0x8000 + (r[3] % 0x2000), flag))
    return res


res256 = scan(256, "2bpp x256")
print()
res128 = scan(128, "2bpp x128")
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


best = []
for r in res256[:3]:
    off = r[3]
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(256)]
    best.append(sheet(page, OUT / ("n256-%06X.png" % off)))
for r in res128[:2]:
    off = r[3]
    page = [PRG[off + i * 16:off + i * 16 + 16] for i in range(128)]
    best.append(sheet(page, OUT / ("n128-%06X.png" % off)))
for p in best:
    print("  sheet -> %s" % p.name)
