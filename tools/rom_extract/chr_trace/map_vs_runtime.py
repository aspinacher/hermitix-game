#!/usr/bin/env python3
"""CL-221e: compare the repo map JSONs against RUNTIME NT tile numbers.

Correct method (CL-220 lesson): a map JSON stores tile CHARACTERS; the tile
NUMBER the PPU fetches comes from data/assets/tiles.json (char -> tileValue,
hex). Comparing runtime NT numbers directly to map characters is meaningless
(CL-221c did exactly that and got 0.000 everywhere).

This script:
  1) builds char -> tile number from tiles.json,
  2) renders every map JSON into its tile-number grid,
  3) slides every runtime NT0 capture over that grid and reports the best
     exact-match ratio and offset.
A high ratio means the map JSON already equals the runtime scene (and where);
a low ratio means the map is a placeholder that still needs ROM truth.
"""
import json
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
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
print("tiles.json chars mapped to numbers:", len(char2num))

maps = {}
for f in sorted(MAPS.glob("*.json")):
    d = json.loads(f.read_text(encoding="utf-8"))
    rows = d.get("tiles") or []
    if not rows:
        continue
    grid = []
    unknown = set()
    for row in rows:
        out = []
        for ch in row:
            if ch in char2num:
                out.append(char2num[ch])
            else:
                unknown.add(ch)
                out.append(None)
        grid.append(out)
    maps[f.stem] = (grid, unknown)
    print("  %-14s %dx%d unmapped chars=%s" % (f.stem, max(len(r) for r in grid), len(grid),
                                             "".join(sorted(unknown))[:20] or "none"))
print()


def read_nt(path):
    rows = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            rows.append(vals)
    return rows


def score(grid, nt, ox, oy):
    ok = 0
    tot = 0
    for y, nr in enumerate(nt):
        gy = oy + y
        if gy >= len(grid):
            break
        gr = grid[gy]
        for x in range(min(len(nr), len(gr) - ox)):
            gv = gr[ox + x]
            if gv is None:
                continue
            tot += 1
            if gv == nr[x]:
                ok += 1
    if not tot:
        return 0.0, 0, 0
    return ok / tot, ok, tot


def best_match(grid, nt):
    H = len(grid)
    W = max(len(r) for r in grid)
    nh = len(nt)
    nw = max(len(r) for r in nt)
    best = (0.0, 0, 0, 0, 0)
    for oy in range(max(1, H - nh + 1)):
        for ox in range(max(1, W - nw + 1)):
            s = score(grid, nt, ox, oy)
            if s[0] > best[0]:
                best = (s[0], s[1], s[2], ox, oy)
    return best


captures = sorted(set(p.name.replace("_nt0.csv", "") for p in CAP.glob("*_nt0.csv")))
rows = []
for tag in captures:
    p = CAP / (tag + "_nt0.csv")
    if not p.exists():
        continue
    nt = read_nt(p)
    if not nt:
        continue
    scores = {}
    for name in sorted(maps):
        scores[name] = best_match(maps[name][0], nt)
    top = max(sorted(scores), key=lambda n: scores[n][0])
    rows.append((scores[top][0], tag, top, scores))
rows.sort(reverse=True)
print("runtime NT vs map JSON tile numbers (best alignment):")
for sc, tag, top, scores in rows[:16]:
    r = scores[top]
    others = " ".join("%s=%.3f" % (n, scores[n][0]) for n in sorted(scores) if n != top)
    print("  %-12s best=%-14s %.4f (%d/%d) at ox=%d oy=%d | %s"
          % (tag, top, r[0], r[1], r[2], r[3], r[4], others))
