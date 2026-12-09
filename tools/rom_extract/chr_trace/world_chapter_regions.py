#!/usr/bin/env python3
"""CL-222: cut ROM-truth chapter map candidates from the static world grid.

CL-222 established: the static grid tile NUMBERS are ROM truth (layout), and
the axis is settled (rom). So world1~world5 can be rebuilt from the grid
instead of being hand-drawn placeholders - at the LAYOUT level (which tile
number sits where), with the pixel art pending the CHR page.

To cut the right regions we need where each chapter lives. Sources:
  * data/rom/map-event-map.json : map_id -> event_idx -> tile_group
  * data/rom/event-points.json  : event points with (x,y)
Event coordinates share the same zero-page variables ($0C/$0D/$0E/$0F) as the
world grid, so they live in the same coordinate space.

This script builds the cell-level tile-number grid (128x32), collects each
map_id event points and their in-grid positions, reports bounding boxes, and
exports each map_id region as a candidate map JSON in CHARACTER form
(tile number -> registered character via data/assets/tiles.json), with
unregistered numbers marked so the gap is explicit rather than silent.
"""
import importlib.util
import json
from collections import Counter
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
ROMDIR = ROOT / "rotk-myriad" / "data" / "rom"
TILES = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"
OUT = ROOT / "rotk-myriad" / "data" / "maps" / "candidates"
OUT.mkdir(parents=True, exist_ok=True)

tiles = json.loads(TILES.read_text(encoding="utf-8"))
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
        num2char.setdefault(int(tv, 16), ch)
    except ValueError:
        continue

world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

cellnums = []
for f in range(NROW):
    row = []
    for d in range(NCOL):
        c = Counter()
        for uc in range(8):
            for ur in range(8):
                for q in range(4):
                    c[world.unit_quads(d, f, uc, ur)[q]] += 1
        row.append(c.most_common(1)[0][0])
    cellnums.append(row)

events = json.loads((ROMDIR / "event-points.json").read_text(encoding="utf-8"))["events"]
mem = json.loads((ROMDIR / "map-event-map.json").read_text(encoding="utf-8"))
m2e = {m["event_idx"]: m for m in mem["map_to_event"]}

print("=== map_id -> event points in grid space ===")
regions = {}
for e in sorted(events, key=lambda x: x["event_idx"]):
    m = m2e.get(e["event_idx"])
    if m is None:
        continue
    pts = [p for p in e["points"] if 0 <= p["x"] < NCOL and 0 <= p["y"] < NROW]
    if not pts:
        continue
    xs = [p["x"] for p in pts]
    ys = [p["y"] for p in pts]
    regions[m["map_id"]] = {
        "event_idx": e["event_idx"],
        "tile_group": m["tile_group"],
        "points": pts,
        "bbox": (min(xs), min(ys), max(xs), max(ys)),
    }
    print("  map_id=%-4s ev=%-3s group=%-3s pts=%2d in-grid  bbox x %3d..%3d y %3d..%3d"
          % (m["map_id"], e["event_idx"], m["tile_group"], len(pts),
             min(xs), max(xs), min(ys), max(ys)))

print()
print("=== export per-map_id candidate maps (cell level, characters) ===")
for map_id, info in sorted(regions.items()):
    x0, y0, x1, y1 = info["bbox"]
    pad = 4
    x0 = max(0, x0 - pad)
    y0 = max(0, y0 - pad)
    x1 = min(NCOL - 1, x1 + pad)
    y1 = min(NROW - 1, y1 + pad)
    rows = []
    missing = Counter()
    for f in range(y0, y1 + 1):
        line = []
        for d in range(x0, x1 + 1):
            n = cellnums[f][d]
            ch = num2char.get(n)
            if ch is None:
                missing[n] += 1
                ch = "?"
            line.append(ch)
        rows.append("".join(line))
    data = {
        "id": "world-mapid%s" % map_id,
        "name": "世界图 map_id=%s 区域（CL-222 静态网格真值候选）" % map_id,
        "isWorld": True,
        "view": {"zoom": 0.5},
        "w": len(rows[0]),
        "h": len(rows),
        "tiles": rows,
        "spawn": {"x": 0, "y": 0, "fx": 1, "fy": 0},
        "npcs": [],
        "exits": [],
        "triggers": [],
        "encounters": [],
        "chests": [],
        "_provenance": {
            "source": "ROM 静态世界网格直读（GRID_BASE=0x32*0x2000+0x1000），CL-222 轴向=rom",
            "map_id": map_id,
            "event_idx": info["event_idx"],
            "tile_group": info["tile_group"],
            "grid_bbox": [x0, y0, x1, y1],
            "event_points_in_grid": len(info["points"]),
            "unregistered_tile_numbers": {("%02X" % n): c for n, c in sorted(missing.items())},
            "note": "布局级真值（tile 号位置）；画面像素待 CHR 页定案。? = 该 tile 号在 tiles.json 未登记",
        },
    }
    p = OUT / ("world-mapid%s-candidate.json" % map_id)
    p.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print("  map_id=%-4s -> %s  %dx%d  unregistered=%s"
          % (map_id, p.name, data["w"], data["h"],
             " ".join("%02X:%d" % (n, c) for n, c in sorted(missing.items())) or "none"))
