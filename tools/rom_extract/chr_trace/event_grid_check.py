#!/usr/bin/env python3
"""CL-222: are event-point coordinates in WORLD-GRID cell space?

Evidence for the hypothesis: event_extract.py records that a record is matched
when its 4 bytes equal zero-page $0C/$0D/$0E/$0F - the SAME variables the world
grid uses for the quadrant index ($0C = vertical, $0E = horizontal). So event
markers should live in the same coordinate space as the 128x32 world grid.

If so: the event points are the ROM truth for WHERE each map_id (chapter) is
located on the world map, which is exactly what is needed to cut world1..world5
out of the grid instead of hand-drawing placeholders.
"""
import json
from collections import Counter
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROMDIR = ROOT / "rotk-myriad" / "data" / "rom"

events = json.loads((ROMDIR / "event-points.json").read_text(encoding="utf-8"))["events"]
mem = json.loads((ROMDIR / "map-event-map.json").read_text(encoding="utf-8"))
m2e = {m["event_idx"]: m for m in mem["map_to_event"]}

allpts = [p for e in events for p in e["points"]]
xs = [p["x"] for p in allpts]
ys = [p["y"] for p in allpts]
print("total event points: %d" % len(allpts))
print("x range %d..%d   y range %d..%d" % (min(xs), max(xs), min(ys), max(ys)))
print("world grid is 128 cols x 32 rows")
print("points with x >= 128: %d" % sum(1 for p in allpts if p["x"] >= 128))
print("points with y >= 32 : %d" % sum(1 for p in allpts if p["y"] >= 32))
inb = [p for p in allpts if p["x"] < 128 and p["y"] < 32]
print("points inside grid  : %d (%.1f%%)" % (len(inb), 100.0 * len(inb) / len(allpts)))
print()

print("=== per map_id: event_idx, tile_group, in-grid point count, coordinate span ===")
rows = []
for e in events:
    m = m2e.get(e["event_idx"])
    if m is None:
        continue
    pts = e["points"]
    ib = [p for p in pts if p["x"] < 128 and p["y"] < 32]
    if ib:
        ixs = [p["x"] for p in ib]
        iys = [p["y"] for p in ib]
        span = "x %d..%d y %d..%d" % (min(ixs), max(ixs), min(iys), max(iys))
    else:
        span = "(none in grid)"
    rows.append((m["map_id"], e["event_idx"], m["tile_group"], len(ib), len(pts), span))
rows.sort()
for r in rows:
    print("  map_id=%-4s ev=%-3s group=%-3s in-grid %d/%-3d  %s" % r)
print()

print("=== are event points themselves clustered on a coarse grid? ===")
print("distinct x values: %d  distinct y values: %d" % (len(set(xs)), len(set(ys))))
print("most common x: %s" % Counter(xs).most_common(8))
print("most common y: %s" % Counter(ys).most_common(8))
