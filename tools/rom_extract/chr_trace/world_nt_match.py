#!/usr/bin/env python3
"""CL-221d: decisive AXIS + CAPTURE test using CHR NUMBERS only.

The static world-grid decode yields, for every 8x8 pixel cell of the 128x32
world, the CHR *number* (the tile index the PPU will fetch). A runtime frame of
that same map has exactly those numbers in its NT. Therefore:

    runtime NT0  ==  static world grid  =>  axis is correct AND the capture
                                           is the world map.

No CHR content, no palette, no pixel work is needed. Only the quadrant-axis
assumption remains, so both axes can be scored against the same captures.

Fast alignment: the NT is a contiguous 32-wide strip of the grid, so index
all grid rows by their 32-tuple hash and look the NT first row up directly,
then verify the following rows at the candidate offset.
"""
import importlib.util
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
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
                            q = 2 * sub_y + sub_x if axis == "rom" else 2 * sub_x + sub_y
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[q]
    return grid


def read_nt(path):
    rows = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            rows.append(vals)
    return rows


def index_grid(grid, width=32):
    H = len(grid)
    W = len(grid[0])
    idx = {}
    for y in range(H):
        row = grid[y]
        for x in range(0, W - width + 1):
            idx.setdefault(tuple(row[x:x + width]), []).append((x, y))
    return idx


def score_at(grid, nt, ox, oy):
    ok = 0
    tot = 0
    for y, nr in enumerate(nt):
        gy = oy + y
        if gy >= len(grid):
            break
        gr = grid[gy]
        for x in range(min(len(nr), len(gr) - ox)):
            tot += 1
            if gr[ox + x] == nr[x]:
                ok += 1
    if not tot:
        return 0.0, 0, 0
    return ok / tot, ok, tot


grids = {a: build_grid(a) for a in ("rom", "hx-first")}
indexes = {a: index_grid(g) for a, g in grids.items()}
for a in sorted(grids):
    g = grids[a]
    flat = [v for row in g for v in row]
    print("static grid axis=%-9s %dx%d distinct=%d max=%02X" % (a, len(g[0]), len(g), len(set(flat)), max(flat)))
print()

captures = sorted(set(p.name.replace("_nt0.csv", "") for p in CAP.glob("*_nt0.csv")))
rows = []
for tag in captures:
    p = CAP / (tag + "_nt0.csv")
    if not p.exists():
        continue
    nt = read_nt(p)
    if not nt:
        continue
    key = tuple(nt[0][:32])
    scores = {}
    for a in sorted(grids):
        cands = indexes[a].get(key, [])
        best = (0.0, 0, 0, 0, 0)
        for cand in cands[:64]:
            s = score_at(grids[a], nt, cand[0], cand[1])
            if s[0] > best[0]:
                best = (s[0], s[1], s[2], cand[0], cand[1])
        if not cands:
            k8 = tuple(nt[0][:8])
            for y in range(len(grids[a])):
                row = grids[a][y]
                for x in range(len(row) - 8 + 1):
                    if tuple(row[x:x + 8]) == k8:
                        s = score_at(grids[a], nt, x, y)
                        if s[0] > best[0]:
                            best = (s[0], s[1], s[2], x, y)
        scores[a] = best
    best_a = max(sorted(scores), key=lambda a: scores[a][0])
    rows.append((scores[best_a][0], tag, best_a, scores))
rows.sort(reverse=True)
print("captures scored by static-grid CHR-number match (axis decided by this metric):")
for score, tag, best_a, scores in rows[:14]:
    r = scores[best_a]
    print("  %-12s best=%.4f (%d/%d) at ox=%d oy=%d | rom=%.4f hx-first=%.4f"
          % (tag, r[0], r[1], r[2], r[3], r[4], scores["rom"][0], scores["hx-first"][0]))
