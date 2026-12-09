#!/usr/bin/env python3
"""CL-222: objective layout statistics for the static world grid.

Codex (image review, confidence 0.78) judged the tile-number fingerprint views
to be real world-map LAYOUT, and asked for boundary-column verification:
are the macro boundaries blank corridors (tile 0) or just a colour change?

This script answers objectively and adds the null control the CL-220 lesson
demands (a high score must beat a shuffled baseline):
  1) run-length statistics of the tile-number grid (real vs column/row-shuffled);
  2) dominant-number share per cell, and the boundary columns;
  3) whether separator columns are blank (number 0) or merely different;
  4) connectivity of the non-blank regions (4-neighbour flood fill) => how many
     separate land masses exist;
  5) the same statistics for the axis-swapped grid (does the axis change layout?).
"""
import importlib.util
import random
from collections import Counter, deque
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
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


def row_runs(grid):
    """Total number of horizontal same-value runs (lower = more contiguous)."""
    total = 0
    for row in grid:
        total += 1
        for i in range(1, len(row)):
            if row[i] != row[i - 1]:
                total += 1
    return total


def longest_run(grid):
    best = 0
    for row in grid:
        cur = 1
        for i in range(1, len(row)):
            if row[i] == row[i - 1]:
                cur += 1
                best = max(best, cur)
            else:
                cur = 1
    return best


def shuffled_null(grid, trials=5):
    """Null control: shuffle each row independently (keeps per-row histogram)."""
    rnd = random.Random(12345)
    out = []
    for _ in range(trials):
        g = [row[:] for row in grid]
        for row in g:
            rnd.shuffle(row)
        out.append((row_runs(g), longest_run(g)))
    return out


def cell_dominant(grid):
    """128x32 grid of dominant tile number per world cell."""
    dom = [[0] * NCOL for _ in range(NROW)]
    for d in range(NCOL):
        for f in range(NROW):
            counts = Counter()
            for uc in range(8):
                for ur in range(8):
                    for q in range(4):
                        counts[world.unit_quads(d, f, uc, ur)[q]] += 1
            dom[f][d] = counts.most_common(1)[0][0]
    return dom


def components(dom):
    """4-neighbour connected components of identical dominant number."""
    seen = [[False] * NCOL for _ in range(NROW)]
    comps = []
    for f in range(NROW):
        for d in range(NCOL):
            if seen[f][d]:
                continue
            val = dom[f][d]
            q = deque([(f, d)])
            seen[f][d] = True
            cells = []
            while q:
                y, x = q.popleft()
                cells.append((y, x))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < NROW and 0 <= nx < NCOL and not seen[ny][nx] and dom[ny][nx] == val:
                        seen[ny][nx] = True
                        q.append((ny, nx))
            comps.append((val, cells))
    return comps


for axis in ("rom", "hx-first"):
    g = build_grid(axis)
    flat = [v for row in g for v in row]
    hist = Counter(flat)
    runs = row_runs(g)
    longest = longest_run(g)
    nulls = shuffled_null(g)
    null_runs = [n[0] for n in nulls]
    null_long = [n[1] for n in nulls]
    print("=== axis=%s ===" % axis)
    print("  tile cells=%d  distinct numbers=%d" % (len(flat), len(hist)))
    print("  horizontal runs: real=%d  shuffled-null mean=%.0f  (real/null = %.3f)" % (
        runs, sum(null_runs) / len(null_runs), runs / (sum(null_runs) / len(null_runs))))
    print("  longest same-value run: real=%d  shuffled-null mean=%.1f" % (longest, sum(null_long) / len(null_long)))
    top = hist.most_common(5)
    print("  top numbers: %s" % " ".join("%02X:%d" % (n, c) for n, c in top))
    dom = cell_dominant(g)
    comps = components(dom)
    comps.sort(key=lambda kv: -len(kv[1]))
    print("  dominant-number components (same-value connected regions): %d" % len(comps))
    for val, cells in comps[:8]:
        ys = [c[0] for c in cells]
        xs = [c[1] for c in cells]
        print("     num=%02X size=%4d  rows %d..%d cols %d..%d" % (
            val, len(cells), min(ys), max(ys), min(xs), max(xs)))
    print()

print("=== boundary columns named by Codex (blank corridor or colour change?) ===")
g = build_grid("rom")
for col in (26, 52, 99):
    vals = [g[y][col * 16 + k] for y in range(len(g)) for k in range(16)]
    c = Counter(vals)
    blank = c.get(0, 0)
    print("  cell col %3d: distinct=%d  tile0 share=%.3f  top=%s" % (
        col, len(c), blank / len(vals), " ".join("%02X:%d" % (n, k) for n, k in c.most_common(4))))
