#!/usr/bin/env python3
"""CL-221g: localise the last palace mismatch (column 29) and test width/shift hypotheses.

CL-221f: palace rows 4..27 match runtime at 29/30 = 0.967, the single mismatch
always being the last map column. Hypotheses:
  H1 the runtime NT is 32 wide and the map is 30 wide => columns 30-31 of the
     runtime belong to the next nametable half, and the map is missing 2 cols;
  H2 the map is shifted by 1 column;
  H3 the map right border column should be a different tile.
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


nt = read_nt(CAP / "city_nt0.csv")
print("runtime NT row width:", len(nt[0]))
for gy in (4, 10, 20):
    mr = rows[gy]
    nr = nt[gy]
    print()
    print("palace row %d chars  : %s" % (gy, "".join(mr)))
    print("map tile numbers     : %s" % " ".join("%02X" % char2num.get(c, 0xFF) for c in mr))
    print("runtime tile numbers : %s" % " ".join("%02X" % v for v in nr))
    print("runtime as chars     : %s" % "".join(num2char.get(v, "?") for v in nr))
    print("map col29 char=%r tile=%02X | runtime col29=%02X (%r) col30=%02X col31=%02X"
          % (mr[29], char2num.get(mr[29], 0xFF), nr[29], num2char.get(nr[29], "?"), nr[30], nr[31]))

print()
print("=== hypothesis: compare map cols 0..29 against runtime cols 1..30 (shift +1) ===")
for gy in (4, 10, 20):
    mr = rows[gy]
    nr = nt[gy]
    a = sum(1 for x in range(30) if char2num.get(mr[x]) == nr[x])
    b = sum(1 for x in range(29) if char2num.get(mr[x]) == nr[x + 1])
    print("  row %2d: align0=%d/30 align+1=%d/29" % (gy, a, b))

print()
print("=== runtime col29 vs map col29 across rows 4..27 ===")
diff = 0
for gy in range(4, 28):
    mr = rows[gy]
    nr = nt[gy]
    if char2num.get(mr[29]) != nr[29]:
        diff += 1
print("  differing rows:", diff, "of 24")
print("  runtime col29 values:", " ".join("%02X" % nt[y][29] for y in range(4, 28)))
print("  map col29 values    :", " ".join("%02X" % char2num.get(rows[y][29], 0xFF) for y in range(4, 28)))
