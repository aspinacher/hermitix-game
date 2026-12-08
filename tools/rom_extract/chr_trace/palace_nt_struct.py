#!/usr/bin/env python3
"""CL-221j: resolve the 58-row palace structure against both NT halves.

CL-221i showed replica rows 4..29 match runtime NT0 rows 4..29 one-to-one.
The replica has 58 rows; NES vertical mirroring gives NT1 (rows 32..63) as the
mirror of NT0 (rows 0..31). Hypothesis H_mirror: replica rows 32..57 are
NT1 rows 0..25 (i.e. the mirrored continuation), and replica rows 30..31 are
NT0 rows 30..31.

Test every alignment of replica rows against (NT0 rows) and (NT1 rows), report
the best global match, and locate the column-29 discrepancy precisely.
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


nt0 = read_nt(CAP / "city_nt0.csv")
nt1 = read_nt(CAP / "city_nt1.csv")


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


print("=== replica row -> best NT row (NT0 and NT1 pools) ===")
for gy in range(len(grid)):
    best = []
    for pool_name, pool in (("NT0", nt0), ("NT1", nt1)):
        for ry, nr in enumerate(pool):
            s, ok, n = row_score(nr, grid[gy])
            best.append((s, pool_name, ry))
    best.sort(reverse=True)
    b = best[0]
    print("  rep %2d -> %s row %2d (%.3f)" % (gy, b[1], b[2], b[0]))

print()
print("=== hypothesis: replica rows 0..31 == NT0 rows 0..31 (same index) ===")
tot_ok = 0
tot_n = 0
for gy in range(min(32, len(grid), len(nt0))):
    s, ok, n = row_score(nt0[gy], grid[gy])
    tot_ok += ok
    tot_n += n
print("  rows 0..31: %d/%d = %.4f" % (tot_ok, tot_n, tot_ok / tot_n))

print()
print("=== hypothesis: replica rows 32..57 == NT1 rows 0..25 (mirrored continuation) ===")
tot_ok2 = 0
tot_n2 = 0
for k in range(26):
    gy = 32 + k
    if gy >= len(grid) or k >= len(nt1):
        break
    s, ok, n = row_score(nt1[k], grid[gy])
    tot_ok2 += ok
    tot_n2 += n
print("  rows 32..57 vs NT1 rows 0..25: %d/%d = %.4f" % (tot_ok2, tot_n2, tot_ok2 / tot_n2 if tot_n2 else 0))

print()
print("=== hypothesis: replica rows 30..57 == NT1 rows 0..27 ===")
tot_ok3 = 0
tot_n3 = 0
for k in range(28):
    gy = 30 + k
    if gy >= len(grid) or k >= len(nt1):
        break
    s, ok, n = row_score(nt1[k], grid[gy])
    tot_ok3 += ok
    tot_n3 += n
print("  rows 30..57 vs NT1 rows 0..27: %d/%d = %.4f" % (tot_ok3, tot_n3, tot_ok3 / tot_n3 if tot_n3 else 0))
