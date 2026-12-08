#!/usr/bin/env python3
"""CL-221l: full structural map of the 58-row replica palace against runtime truth.

CL-221k showed replica rows 30..57 match rows from DIFFERENT captures
(replica_story7/after_caocao, replica_story5/wk026, world_probe/g_city), i.e.
the 58-row replica map is a CONCATENATION OF SEVERAL PALACE ROOMS, while the
ROM nametable can hold at most 32 rows per room.

This script:
  1) for every replica row, finds the best (capture-page, NT row) match;
  2) groups replica rows by the capture they came from -> room segmentation;
  3) exports the runtime-truth NT of the throne-hall capture as a candidate map
     JSON (tile number -> registered character, reverse of tiles.json), so the
     replacement can be wired without hand transcription.
"""
import json
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".workbuddy" / "tools" / "out"
MAPS = ROOT / "rotk-myriad" / "data" / "maps"
TILES = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"
CAND = MAPS / "candidates"
CAND.mkdir(parents=True, exist_ok=True)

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
grid = [[char2num.get(ch) for ch in row] for row in rows]


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


PALACE_CAPS = [
    "world_probe/g_city_nt0.csv",
    "world_probe/city_nt0.csv",
    "replica_story7/after_caocao_nt0.csv",
    "replica_story5/wk026_f12053_nt0.csv",
]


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


pools = []
for rel in PALACE_CAPS:
    p = OUT / rel
    if p.exists():
        pools.append((rel, read_nt(p)))
print("palace candidate capture pages:", len(pools))
print()

print("replica row -> best (capture, NT row)  [room segmentation]")
segments = []
cur = None
for gy in range(len(grid)):
    best = (0.0, "-", -1)
    for name, pool in pools:
        for ry, nr in enumerate(pool):
            s, ok, n = row_score(nr, grid[gy])
            if s > best[0]:
                best = (s, name, ry)
    print("  rep %2d -> %-42s row %2d (%.3f)" % (gy, best[1], best[2], best[0]))
    src = best[1]
    if cur is None or cur[0] != src:
        cur = [src, gy, gy]
        segments.append(cur)
    else:
        cur[2] = gy
print()
print("room segmentation by source capture (rough):")
for src, a, b in segments:
    print("  replica rows %2d..%2d  <- %s" % (a, b, src))
print()

src_name = "world_probe/g_city_nt0.csv"
truth = read_nt(OUT / src_name)
chars = []
unknown = set()
for row in truth:
    line = []
    for v in row:
        ch = num2char.get(v)
        if ch is None:
            unknown.add(v)
            line.append("?")
        else:
            line.append(ch)
    chars.append("".join(line))
out = {
    "id": "xuzhou_palace_runtime_candidate",
    "name": "徐州宫殿（运行态真值候选 · CL-221）",
    "source": "运行态 NT 直读：%s（每页 30 行 x 32 列，NES NT 高 32 行）" % src_name,
    "note": "tile 号经 data/assets/tiles.json 的 tileValue 反查为已登记字符；? 表示该 tile 号在 tiles.json 未登记，需补登记",
    "w": len(chars[0]) if chars else 0,
    "h": len(chars),
    "tiles": chars,
}
(CAND / "xuzhou_palace_runtime_candidate.json").write_text(
    json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
print("exported candidate:", CAND / "xuzhou_palace_runtime_candidate.json")
print("  size %dx%d, unregistered tile numbers: %s" % (out["w"], out["h"], " ".join("%02X" % v for v in sorted(unknown)) or "none"))
