#!/usr/bin/env python3
"""CL-221k: locate replica palace rows 30..57 across ALL existing captures.

CL-221j: replica rows 0..29 match runtime NT0 rows 0..29 (0.8467 overall, rows 4..29
at 0.967). Rows 30..57 match neither NT half of the "city" capture.

This script scans every *_nt0.csv / *_nt1.csv capture in the repo and, for each
replica row 30..57, reports the best (capture, page, row) match. That tells us
whether the lower replica rows come from another palace screen (a different
capture) rather than from the single NT we compared against.
"""
import json
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".workbuddy" / "tools" / "out"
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


captures = []
for nt in sorted(OUT.rglob("*_nt0.csv")) + sorted(OUT.rglob("*_nt1.csv")):
    try:
        r = read_nt(nt)
    except Exception:
        continue
    if r:
        captures.append((str(nt.relative_to(ROOT)), r))
print("capture pages scanned:", len(captures))
print()


def row_score(a, b):
    ok = 0
    n = 0
    for x in range(min(len(a), len(b))):
        gv = b[x]
        if gv is None:
            continue
        n += 1
        if gv == a[x]:
            ok += 1
    if not n:
        return 0.0, 0, 0
    return ok / n, ok, n


print("replica rows 30..57 -> best (capture page, NT row) match")
for gy in range(30, len(grid)):
    best = []
    for name, pool in captures:
        for ry, nr in enumerate(pool):
            s, ok, n = row_score(nr, grid[gy])
            if s > 0:
                best.append((s, name, ry))
    best.sort(reverse=True)
    b = best[0] if best else (0.0, "-", -1)
    print("  rep %2d -> %-58s row %2d (%.3f)" % (gy, b[1], b[2], b[0]))
