#!/usr/bin/env python3
"""CL-221f: per-row fidelity of the repo palace map vs runtime NT truth.

The xuzhou_palace map JSON stores tile CHARACTERS; the runtime NT stores tile
NUMBERS. Comparing them needs data/assets/tiles.json (char -> tileValue).

Output: for each runtime capture that overlaps the palace, the per-row exact
match ratio and the mismatching columns, so the replica remaining gaps are
localised instead of hidden behind one aggregate number.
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


def report(tag, oy):
    nt = read_nt(CAP / (tag + "_nt0.csv"))
    print("=== %s (palace rows %d..) ===" % (tag, oy))
    tot_ok = 0
    tot_n = 0
    for y, nr in enumerate(nt):
        gy = oy + y
        if gy >= len(grid):
            break
        gr = grid[gy]
        bad = []
        ok = 0
        n = 0
        for x in range(min(len(nr), len(gr))):
            gv = gr[x]
            if gv is None:
                continue
            n += 1
            if gv == nr[x]:
                ok += 1
            else:
                bad.append((x, gv, nr[x]))
        if n == 0:
            continue
        tot_ok += ok
        tot_n += n
        flag = ""
        if bad:
            flag = "  mismatch cols: " + ",".join(str(b[0]) for b in bad[:12])
        print("  row %2d: %3d/%3d = %.3f%s" % (gy, ok, n, ok / n, flag))
    if tot_n:
        print("  TOTAL %d/%d = %.4f" % (tot_ok, tot_n, tot_ok / tot_n))
    print()


report("city", 0)
report("world", 22)
