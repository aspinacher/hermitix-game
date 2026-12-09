#!/usr/bin/env python3
"""CL-222: decisive test — can the STATIC world grid explain the existing maps?

Hypothesis H_grid: the static 128x32 world-grid decode (ROM tables, no runtime
frame needed) yields the exact tile NUMBERS the PPU fetches. If so, the whole
128x32 grid is ROM truth for map LAYOUT (walkability, roads, walls), and
world1~world5 can be rebuilt from it without ever capturing a runtime frame.

Test: convert each map JSON (characters -> tile numbers via tiles.json) and
slide it over the static grid; report the best match ratio and offset.
A high ratio means H_grid holds and the existing maps were themselves derived
from the grid (or the grid matches them).
"""
import importlib.util
import json
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
MAPS = ROOT / "rotk-myriad" / "data" / "maps"
TILES = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"

tiles = json.loads(TILES.read_text(encoding="utf-8"))
char2num = {}
for t in tiles:
    ch = t.get("tile")
    tv = t.get("tileValue")
    if ch is None or tv is None:
        continue
    tv = str(tv).strip()
    if not tv:
        continue
    try:
        char2num[ch] = int(tv, 16)
    except ValueError:
        continue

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


def score(grid, mg, ox, oy):
    ok = 0
    tot = 0
    for y, mr in enumerate(mg):
        gy = oy + y
        if gy >= len(grid):
            break
        gr = grid[gy]
        for x in range(min(len(mr), len(gr) - ox)):
            gv = gr[ox + x]
            if gv is None:
                continue
            tot += 1
            if gv == mr[x]:
                ok += 1
    if not tot:
        return 0.0, 0, 0
    return ok / tot, ok, tot


grids = {a: build_grid(a) for a in ("rom", "hx-first")}
for a in sorted(grids):
    g = grids[a]
    flat = [v for row in g for v in row]
    print("static grid axis=%-9s %dx%d distinct=%d" % (a, len(g[0]), len(g), len(set(flat))))
print()

maps = {}
for f in sorted(MAPS.glob("world*.json")):
    d = json.loads(f.read_text(encoding="utf-8"))
    rows = d.get("tiles") or []
    if not rows:
        continue
    mg = []
    unknown = set()
    for row in rows:
        out = []
        for ch in row:
            if ch in char2num:
                out.append(char2num[ch])
            else:
                unknown.add(ch)
                out.append(None)
        mg.append(out)
    maps[f.stem] = (mg, unknown)
    print("  %-8s %dx%d unmapped=%s" % (f.stem, max(len(r) for r in mg), len(mg), "".join(sorted(unknown)) or "none"))
print()

for name in sorted(maps):
    mg, _ = maps[name]
    mh = len(mg)
    mw = max(len(r) for r in mg)
    for a in sorted(grids):
        grid = grids[a]
        H = len(grid)
        W = len(grid[0])
        best = (0.0, 0, 0, 0, 0)
        for oy in range(max(1, H - mh + 1)):
            for ox in range(max(1, W - mw + 1)):
                s = score(grid, mg, ox, oy)
                if s[0] > best[0]:
                    best = (s[0], s[1], s[2], ox, oy)
        print("  %-8s axis=%-9s best=%.4f (%d/%d) at ox=%d oy=%d" % (name, a, best[0], best[1], best[2], best[3], best[4]))
