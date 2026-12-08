#!/usr/bin/env python3
"""CL-221h: complete palace fidelity table (all 64 runtime NT rows vs 58 map rows).

Runtime truth: world_probe/city_nt0.csv + city_nt1.csv give the two 32x30
nametable halves as the emulator saw them (960 entries each, rows 0..29 per
half => full 64-row NT, with vertical mirroring making NT0 rows 32..63 the
mirror of rows 0..31).

Map: rotk-myriad/data/maps/xuzhou_palace.json stores tile CHARACTERS; the tile
NUMBER comes from data/assets/tiles.json (char -> tileValue).

Output: per NT row, exact-match count and the mismatching columns; then the
totals for rows 0..57 (the map height) and the width diagnosis.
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
num2char = {}
for t in tiles:
    ch = t.get("tile")
    tv = t.get("tileValue")
    if ch is None or tv is None:
        continue
    tv = str(tv).strip()
    if not tv:
        continue
    try:
        n = int(tv, 16)
    except ValueError:
        continue
    char2num[ch] = n
    num2char.setdefault(n, ch)

d = json.loads((MAPS / "xuzhou_palace.json").read_text(encoding="utf-8"))
rows = d.get("tiles") or []


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


nt0 = read_nt(CAP / "city_nt0.csv")
nt1 = read_nt(CAP / "city_nt1.csv")
nt_rows = nt0 + nt1
print("runtime NT rows:", len(nt_rows), "width:", len(nt_rows[0]))
print("map rows:", len(rows), "width:", max(len(r) for r in rows))
print()

tot_ok = 0
tot_n = 0
colfail = {}
for gy in range(min(len(rows), len(nt_rows))):
    mr = rows[gy]
    nr = nt_rows[gy]
    ok = 0
    n = 0
    bad = []
    for x in range(min(len(mr), len(nr))):
        gv = char2num.get(mr[x])
        if gv is None:
            continue
        n += 1
        if gv == nr[x]:
            ok += 1
        else:
            bad.append(x)
            colfail[x] = colfail.get(x, 0) + 1
    tot_ok += ok
    tot_n += n
    mark = "" if not bad else (" cols=" + ",".join(str(b) for b in bad[:10]))
    print("  row %2d: %3d/%3d = %.3f%s" % (gy, ok, n, ok / n if n else 0, mark))
print()
print("TOTAL rows 0..%d: %d/%d = %.4f" % (min(len(rows), len(nt_rows)) - 1, tot_ok, tot_n, tot_ok / tot_n))
print("mismatch count by column:", dict(sorted(colfail.items())))
print()
print("=== right-edge diagnosis: map col 29 vs runtime cols 28..31 (row 4) ===")
print("  map  col28..29 chars:", rows[4][28:30], "tiles:",
      ["%02X" % char2num.get(c, 0xFF) for c in rows[4][28:30]])
print("  runtime col28..31 tiles:", ["%02X" % v for v in nt_rows[4][28:32]])
print("  runtime col28..31 chars:", "".join(num2char.get(v, "?") for v in nt_rows[4][28:32]))
print()
print("=== how many runtime rows have cols 30-31 == 0A ? ===")
cnt = sum(1 for r in nt_rows if r[30] == 0x0A and r[31] == 0x0A)
print("  rows with cols30-31 both 0A: %d / %d" % (cnt, len(nt_rows)))
