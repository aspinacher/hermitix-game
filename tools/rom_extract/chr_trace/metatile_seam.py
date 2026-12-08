#!/usr/bin/env python3
"""CL-220c: decisive metatile-internal seam test for world-map CHR source.

Why this replaces the old across-cell seam test
----------------------------------------------
Across-cell seams (right edge of world cell A vs left edge of world cell B)
are NOT required to be pixel-continuous: neighbouring world cells may hold
completely different terrain (mountain next to road, coast next to grass).
The old "接缝连续率" therefore measured an unrelated quantity and could be
maximised by making almost every tile blank.

What IS required by construction: the ROM composes every 16x16 map unit
from FOUR 8x8 CHR tiles (the 4-byte tile-table record). Those four tiles
form one 16x16 image, so their touching edges MUST match exactly. This is
the metatile-internal seam and it is independent of which CHR source is
assumed only in the sense that the CHR *numbers* are fixed; the *content*
depends on the source, so the test discriminates sources.

Test (per axis mapping, mirroring cell_image):
  rec = (q0,q1,q2,q3) with
    rom      : q = 2*sub_y+sub_x  -> TL,TR,BL,BR
    hx-first : q = 2*sub_x+sub_y  -> TL,BL,TR,BR
  horizontal internal seams: (TL|TL+1) and (BL|BL+1)
  vertical   internal seams: (TL|TL+2) and (TR|TR+2)

Metric: ink-aware pixel agreement (a seam pixel counts only when at least
one side is non-zero) + permutation null + content diversity guard.
"""
import importlib.util
import random
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
prg = ROM.read_bytes()[16:]
NCOL, NROW = wmr.NCOL, wmr.NROW
world = wmr.World(str(ROM), axis="rom")


def quads(rec, axis):
    if axis == "rom":
        return rec[0], rec[1], rec[2], rec[3]      # TL,TR,BL,BR
    return rec[0], rec[2], rec[1], rec[3]          # TL,BL,TR,BR


def units(axis):
    for d in range(NCOL):
        for f in range(NROW):
            for uc in range(8):
                for ur in range(8):
                    yield quads(world.unit_quads(d, f, uc, ur), axis)


def col(t, c):
    p0, p1 = t[:8], t[8:16]
    bit = 7 - c
    return [((p0[y] >> bit) & 1) | (((p1[y] >> bit) & 1) << 1) for y in range(8)]


def row(t, r):
    p0, p1 = t[:8], t[8:16]
    bit = 7 - r
    return [((p0[c] >> bit) & 1) | (((p1[c] >> bit) & 1) << 1) for c in range(8)]


def internal_seams(axis):
    """yield (tileA, tileB, kind) for the four internal seams of each unit."""
    for tl, tr, bl, br in units(axis):
        yield tl, tr, "h"     # top half: TL | TR
        yield bl, br, "h"     # bottom half: BL | BR
        yield tl, bl, "v"     # left half: TL above BL
        yield tr, br, "v"     # right half: TR above BR


def ink(mapping, axis):
    ok = tot = 0
    for a, b, kind in internal_seams(axis):
        ta, tb = mapping.get(a, b"\x00" * 16), mapping.get(b, b"\x00" * 16)
        if kind == "h":
            pa, pb = col(ta, 7), col(tb, 0)
        else:
            pa, pb = row(ta, 7), row(tb, 0)
        for x, y in zip(pa, pb):
            if x or y:
                tot += 1
                ok += (x == y)
    return ok, tot


def source(bank, cpu, count=0x100, stride=8, plane1_zero=True):
    src = bank * 0x2000 + (cpu - 0x8000)
    out = []
    for k in range(count):
        if stride == 16:
            out.append(bytes(prg[src + k * 16: src + k * 16 + 16]))
        elif plane1_zero:
            out.append(bytes(prg[src + k * 8: src + k * 8 + 8]) + b"\x00" * 8)
        else:
            out.append(b"\x00" * 8 + bytes(prg[src + k * 8: src + k * 8 + 8]))
    return out


USED = sorted({n for tl, tr, bl, br in units("rom") for n in (tl, tr, bl, br)})
print("units sample tile numbers: %d (0x%02X..0x%02X)" % (len(USED), USED[0], USED[-1]))


def ink_split(mapping, axis):
    """ink-aware agreement split by seam orientation (h = horizontal pair, v = vertical pair).
    NOTE: for axis hx-first the roles of the two pair families swap, so h/v are
    what actually discriminate the axis (the pooled total is axis-invariant)."""
    res = {"h": [0, 0], "v": [0, 0]}
    for a, b, kind in internal_seams(axis):
        ta, tb = mapping.get(a, b"\x00" * 16), mapping.get(b, b"\x00" * 16)
        if kind == "h":
            pa, pb = col(ta, 7), col(tb, 0)
        else:
            pa, pb = row(ta, 7), row(tb, 0)
        slot = res[kind]
        for x, y in zip(pa, pb):
            if x or y:
                slot[1] += 1
                slot[0] += (x == y)
    return res


def evaluate(label, tiles, nulls=0, seed=20261209):
    mapping = {n: tiles[n] for n in USED}
    out = {}
    for axis in ("rom", "hx-first"):
        ok, tot = ink(mapping, axis)
        out[axis] = (ok / max(tot, 1), ok, tot)
    contents = {}
    for n in USED:
        contents[mapping[n]] = contents.get(mapping[n], 0) + 1
    most = max(contents.values()) / len(USED)
    best = max(out[a][0] for a in out)
    sr = ink_split(mapping, "rom")
    sh = ink_split(mapping, "hx-first")
    print("%-46s rom=%.4f h=%.4f v=%.4f | hx=%.4f h=%.4f v=%.4f | distinct=%d most=%.3f"
          % (label, out["rom"][0],
             sr["h"][0] / max(sr["h"][1], 1), sr["v"][0] / max(sr["v"][1], 1),
             out["hx-first"][0],
             sh["h"][0] / max(sh["h"][1], 1), sh["v"][0] / max(sh["v"][1], 1),
             len(contents), most))
    if nulls:
        rnd = random.Random(seed)
        pool = list(mapping.values())
        vals = []
        for _ in range(nulls):
            perm = rnd.sample(pool, len(USED))
            pm = dict(zip(USED, perm))
            vals.append(max(ink(pm, a)[0] / max(ink(pm, a)[1], 1) for a in ("rom", "hx-first")))
        vals.sort()
        print("%-46s NULL n=%d p50=%.4f p90=%.4f max=%.4f"
              % ("  permutation null", nulls, vals[len(vals)//2], vals[int(len(vals)*0.9)], vals[-1]))
    return best


# CL-220 byte-level facts:
#   $DF93 : bank $0E, CPU $9400, mode1 (1bpp), target PT1 $1000-$17FF, 128 tiles
#   $DFA6 : bank = (($49>>3)<<1)+$10, src CPU $8000+8*($49&7), mode0 (2bpp), target $1800-$1FFF
CANDIDATES = {
    "df93 bank$0E $9400 1bpp": source(0x0E, 0x9400),
    "df93 bank$0E $9400 plane1-first": source(0x0E, 0x9400, plane1_zero=False),
    "df93 bank$0E $9400 2bpp": source(0x0E, 0x9400, stride=16),
    "dfa6 bank$10 $8010 2bpp": source(0x10, 0x8010, stride=16),
    "dfa6 bank$12 $8010 2bpp": source(0x12, 0x8010, stride=16),
    "dfa6 bank$14 $8010 2bpp": source(0x14, 0x8010, stride=16),
    "dfa6 bank$16 $8010 2bpp": source(0x16, 0x8010, stride=16),
    "legacy bank$18 $8010 2bpp": source(0x18, 0x8010, stride=16),
}
for label, tiles in CANDIDATES.items():
    evaluate(label, tiles, nulls=12 if label.startswith("df93 bank$0E $9400 1bpp") else 0)
