#!/usr/bin/env python3
"""CL-221i: find which replica row each runtime NT row corresponds to.

Runtime truth: palace NT is 32 rows (NES limit). Replica map is 58 rows.
Question: is the replica a concatenation / rearrangement of the true NT rows?
For every runtime NT row 0..31, score every replica row 0..57 by exact tile-number
match and report the best pairing.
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

d = json.loads((MAPS / "xuzhou_palace.json").read_text(encoding="utf-8"))
rows = d.get("tiles") or []
grid = [[char2num.get(ch) for ch in row] for row in rows]


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


nt = read_nt(CAP / "city_nt0.csv")
print("runtime NT rows:", len(nt), "replica rows:", len(grid))
print()
print("rt_row -> best replica row (match ratio), 2nd best")
for ry, nr in enumerate(nt):
    scores = []
    for gy, gr in enumerate(grid):
        ok = 0
        n = 0
        for x in range(min(len(nr), len(gr))):
            gv = gr[x]
            if gv is None:
                continue
            n += 1
            if gv == nr[x]:
                ok += 1
        if n:
            scores.append((ok / n, gy))
    scores.sort(reverse=True)
    b = scores[0] if scores else (0.0, -1)
    s = scores[1] if len(scores) > 1 else (0.0, -1)
    print("  rt %2d -> rep %2d (%.3f)   2nd: rep %2d (%.3f)" % (ry, b[1], b[0], s[1], s[0]))
