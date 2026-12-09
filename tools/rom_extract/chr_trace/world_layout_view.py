#!/usr/bin/env python3
"""CL-222: source-independent LAYOUT view of the 128x32 world grid.

Why this works when the CHR source is unsettled: the static grid decode yields
tile NUMBERS (indices), not pixels. Which pixel art a number maps to is exactly
the open question - but WHICH NUMBER sits at which cell is ROM truth regardless.
So we can visualise the layout by colouring each distinct tile number with a
distinct colour: terrain/road/water structure becomes visible even with the
wrong CHR page.

Outputs:
  * .tmp/world-layout/tile-number-<axis>.png   (full 2048x512 tile grid, downsampled)
  * .tmp/world-layout/cell-overview.png         (128x32 cells, one colour per dominant number)
  * stdout: per-cell dominant number + number histogram
"""
import importlib.util
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
OUT = ROOT / ".tmp" / "world-layout"
OUT.mkdir(parents=True, exist_ok=True)

world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW


def build_grid(axis):
    W = NCOL * 16
    H = NROW * 16
    grid = [[0] * W for _ in range(H)]
    for d in range(NCOL):
        for f in range(NROW):
            for uc in range(8):
                for ur in range(8):
                    rec = world.unit_quads(d, f, uc, ur)
                    for sub_y in range(2):
                        for sub_x in range(2):
                            if axis == "rom":
                                q = 2 * sub_y + sub_x
                            else:
                                q = 2 * sub_x + sub_y
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[q]
    return grid


def palette_for(nums):
    """Distinct, high-contrast colour per tile number (deterministic)."""
    pal = {}
    ordered = sorted(nums)
    for i, n in enumerate(ordered):
        h = (n * 47) % 360
        import colorsys
        r, g, b = colorsys.hsv_to_rgb(h / 360.0, 0.85, 0.95)
        pal[n] = (int(r * 255), int(g * 255), int(b * 255))
    return pal


grids = {a: build_grid(a) for a in ("rom", "hx-first")}
for axis in ("rom", "hx-first"):
    g = grids[axis]
    flat = [v for row in g for v in row]
    nums = sorted(set(flat))
    pal = palette_for(nums)
    img = Image.new("RGB", (len(g[0]), len(g)), (0, 0, 0))
    px = img.load()
    for y in range(len(g)):
        row = g[y]
        for x in range(len(row)):
            px[x, y] = pal[row[x]]
    # downsample 2x for size, keep NEAREST so blocks stay crisp
    small = img.resize((img.width // 2, img.height // 2), Image.NEAREST)
    small = small.resize((small.width * 2, small.height * 2), Image.NEAREST)
    p = OUT / ("tile-number-%s.png" % axis)
    small.save(p)
    print("[layout] %s -> %s (%dx%d, %d distinct numbers)" % (axis, p.name, small.width, small.height, len(nums)))
    # cell-level dominant number overview
    dom = Image.new("RGB", (NCOL, NROW), (0, 0, 0))
    dpx = dom.load()
    for d in range(NCOL):
        for f in range(NROW):
            counts = {}
            for uc in range(8):
                for ur in range(8):
                    for q in range(4):
                        v = world.unit_quads(d, f, uc, ur)[q]
                        counts[v] = counts.get(v, 0) + 1
            best = max(counts.items(), key=lambda kv: kv[1])[0]
            dpx[d, f] = pal[best]
    dom2 = dom.resize((NCOL * 8, NROW * 8), Image.NEAREST)
    p2 = OUT / "cell-overview.png"
    dom2.save(p2)
    print("[layout] cell overview -> %s (%dx%d)" % (p2.name, dom2.width, dom2.height))
    # histogram
    hist = {}
    for v in flat:
        hist[v] = hist.get(v, 0) + 1
    top = sorted(hist.items(), key=lambda kv: -kv[1])[:12]
    print("[layout] axis=%s top numbers: %s" % (axis, " ".join("%02X:%d" % (n, c) for n, c in top)))
    print()
