#!/usr/bin/env python3
"""CL-221c: identify which scene each existing runtime capture really is.

Method: compare each capture NT0 against the repo map JSONs (xuzhou, xuzhou_palace,
world1..5) by tile-number match over the visible window, and against the
static world-grid CHR domain 0x00-0x6E (95 distinct) decoded from ROM.

A genuine 128x32 world-map frame must show tile numbers mostly <=0x6E.
"""
import json
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
MAPS = ROOT / "rotk-myriad" / "data" / "maps"

maps = {}
for f in MAPS.glob("*.json"):
    try:
        d = json.loads(f.read_text(encoding="utf-8"))
    except Exception:
        continue
    rows = d.get("tiles") or []
    if rows:
        maps[f.stem] = rows
print("map JSONs:", sorted(maps))
for k in sorted(maps):
    rows = maps[k]
    flat = "".join(rows)
    print("  %-14s %dx%d tile-domain max=%02X distinct=%d"
          % (k, max(len(r) for r in rows), len(rows), max((ord(c) for c in flat)), len(set(flat))))
print()


def read_nt(path):
    rows = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            rows.append(vals)
    return rows


def best_map_match(nt):
    out = []
    for name in sorted(maps):
        rows = maps[name]
        mw = max(len(r) for r in rows)
        mh = len(rows)
        if mh < 1 or mw < 1:
            continue
        best = (0.0, 0, 0)
        for oy in range(max(1, mh - 30 + 1)):
            for ox in range(max(1, mw - 32 + 1)):
                ok = 0
                tot = 0
                for y in range(min(30, mh - oy)):
                    mr = rows[oy + y]
                    nr = nt[y]
                    for x in range(min(32, len(nr))):
                        if ox + x >= len(mr):
                            continue
                        want = ord(mr[ox + x])
                        if want > 0xFF:
                            continue
                        tot += 1
                        if want == nr[x]:
                            ok += 1
                if tot and ok / tot > best[0]:
                    best = (ok / tot, ok, tot)
        out.append((best[0], name, best[1], best[2]))
    out.sort(reverse=True)
    return out


captures = sorted(set(p.name.replace("_nt0.csv", "") for p in CAP.glob("*_nt0.csv")))
print("captures in world_probe:", len(captures))
for tag in captures:
    p = CAP / (tag + "_nt0.csv")
    if not p.exists():
        continue
    nt = read_nt(p)
    if not nt:
        continue
    flat = [v for row in nt for v in row]
    inrange = sum(1 for v in flat if v <= 0x6E)
    cov = inrange / len(flat)
    matches = best_map_match(nt)
    top = matches[0]
    meta = CAP / (tag + "_meta.txt")
    ctrl = "?"
    scroll = "?"
    if meta.exists():
        txt = meta.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"ctrl=([0-9A-F]+) scroll=\((\d+),(\d+)\)", txt)
        if m:
            ctrl = m.group(1)
            scroll = "(%s,%s)" % (m.group(2), m.group(3))
    print("  %-12s ctrl=%s scroll=%-10s nt<=0x6E %.3f distinct=%-3d | best map %-14s %.3f (%d/%d)"
          % (tag, ctrl, scroll, cov, len(set(flat)), top[1], top[0], top[2], top[3]))
