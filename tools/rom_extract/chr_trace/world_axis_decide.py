#!/usr/bin/env python3
"""CL-222: DECISIVE axis decision from the static world grid layout statistics.

CL-219/220 left the quadrant axis undecided because every available metric was
pixel-based and could be fooled (trivial blank matches, CL-220 lesson). The
static grid gives a CHR-source-INDEPENDENT signal: tile NUMBERS. The correct
axis should produce a more coherent layout (longer same-value runs, fewer
transitions) because a metatile quadrants share terrain semantics.

Metric: transition count (lower = more coherent) and longest same-value run
(higher = more coherent), plus a per-row-shuffle null control for scale.

All four quadrant orderings are covered, not just the two previously considered.
"""
import importlib.util
import random
from collections import Counter
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

QUADS = {
    "rom":       lambda sx, sy: sx + 2 * sy,
    "hx-first":  lambda sx, sy: sy + 2 * sx,
    "row-major": lambda sx, sy: sy + 2 * (1 - sx),
    "col-major": lambda sx, sy: (1 - sy) + 2 * sx,
}


def build_grid(qmap):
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
                            q = qmap(sub_x, sub_y)
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[q]
    return grid


def row_runs(grid):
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


def null_stats(grid, trials=5):
    rnd = random.Random(12345)
    runs = []
    longs = []
    for _ in range(trials):
        g = [row[:] for row in grid]
        for row in g:
            rnd.shuffle(row)
        runs.append(row_runs(g))
        longs.append(longest_run(g))
    return sum(runs) / len(runs), sum(longs) / len(longs)


def vertical_runs(grid):
    total = 0
    W = len(grid[0])
    for x in range(W):
        total += 1
        for y in range(1, len(grid)):
            if grid[y][x] != grid[y - 1][x]:
                total += 1
    return total


print("axis        h_runs   v_runs     h+v   longest  null_runs null_long runs/null long/null")
results = []
for name in ("rom", "hx-first", "row-major", "col-major"):
    g = build_grid(QUADS[name])
    hr = row_runs(g)
    vr = vertical_runs(g)
    lg = longest_run(g)
    nr, nl = null_stats(g)
    results.append((name, hr, vr, lg, nr, nl))
    print("%-10s %8d %8d %8d %8d %10.0f %9.1f %10.3f %10.2f" % (
        name, hr, vr, hr + vr, lg, nr, nl, (hr + vr) / nr, lg / nl))

best = min(results, key=lambda kv: kv[1] + kv[2])
bl = max(results, key=lambda kv: kv[3])
print()
print("lowest transition count (most coherent): %s (h+v=%d)" % (best[0], best[1] + best[2]))
print("longest same-value run: %s (%d tiles)" % (bl[0], bl[3]))
if best[0] == bl[0]:
    print("=> AXIS VERDICT: %s" % best[0])
else:
    print("=> AXIS VERDICT: SPLIT (transitions favour %s, longest-run favours %s)" % (best[0], bl[0]))

print()
print("=== blank-driven check (tile 0 share per axis) ===")
for name in ("rom", "hx-first", "row-major", "col-major"):
    g = build_grid(QUADS[name])
    flat = [v for row in g for v in row]
    c = Counter(flat)
    zero = c.get(0, 0) / len(flat)
    print("  %-10s tile0 share=%.4f  distinct=%d" % (name, zero, len(c)))
