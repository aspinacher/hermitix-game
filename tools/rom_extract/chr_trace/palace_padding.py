#!/usr/bin/env python3
"""CL-221m: quantify the replicated-padding block in the 58-row replica palace.

Evidence so far:
  * replica rows 34..51 are exact copies of rows 26..29 (an 8-row block
    repeated three times), with several further rows repeated verbatim
    (31/33/39/41/47/49/55 == row 19 or 25);
  * Codex visual review says the lower half is a mirrored, mechanically
    repeated corridor with no counterpart in the runtime-truth 32x30 NT.

This script detects maximal exactly-repeated row blocks so the padding extent
is a number, not an impression, and lists which replica rows have ANY runtime
counterpart (best match over all palace captures) with its score.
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

print("=== repeated row blocks (exact string equality) ===")
first = {}
for i, r in enumerate(rows):
    first.setdefault(r, i)
runs = []
i = 0
while i < len(rows):
    r = rows[i]
    if r not in first:
        i += 1
        continue
    j = i + 1
    while j < len(rows) and rows[j] == r:
        j += 1
    if j - i > 1:
        runs.append((i, j - 1, first[r], j - i))
    i = j
for a, b, orig, n in runs:
    print("  rows %2d..%2d (%2d rows) identical to row %2d" % (a, b, n, orig))

dup_rows = []
for i, r in enumerate(rows):
    if first[r] != i:
        dup_rows.append((i, first[r]))
print("  rows that are verbatim copies of an earlier row: %d / %d" % (len(dup_rows), len(rows)))
print("  distinct row contents: %d" % len(set(rows)))


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


PALACE_CAPS = [
    "world_probe/g_city_nt0.csv", "world_probe/city_nt0.csv",
    "world_probe/g_world_nt0.csv", "world_probe/world_nt0.csv",
    "replica_story7/after_caocao_nt0.csv", "replica_story5/wk026_f12053_nt0.csv",
]
pools = []
for rel in PALACE_CAPS:
    p = OUT / rel
    if p.exists():
        pools.append((rel, read_nt(p)))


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
    return (ok / n if n else 0.0), ok, n


print()
print("=== each replica row: best runtime match over palace captures ===")
grid = [[char2num.get(c) for c in r] for r in rows]
no_counterpart = []
for gy in range(len(grid)):
    best = (0.0, "-", -1)
    for name, pool in pools:
        for ry, nr in enumerate(pool):
            s, ok, n = row_score(nr, grid[gy])
            if s > best[0]:
                best = (s, name, ry)
    marker = "" if best[0] >= 0.95 else "   <-- no exact runtime counterpart"
    if best[0] < 0.95:
        no_counterpart.append(gy)
    print("  rep %2d -> %-42s row %2d (%.3f)%s" % (gy, best[1], best[2], best[0], marker))
print()
print("replica rows WITHOUT an exact runtime counterpart: %d -> %s" % (len(no_counterpart), no_counterpart))
