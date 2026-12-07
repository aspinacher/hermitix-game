#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
grid_to_map.py —— 缝合后的 (tile,palette) 网格 → Godot 地图 JSON

把 .tmp/rom_city_grid_v2.csv 这类绝对网格转成 rotk-myriad/data/maps/*.json 的 tiles 行字符串。

tile 字符来源: rotk-myriad/data/assets/tiles.json 的 (tileValue, palette) 反查表。
未登记的 (tile,palette) 组合 → 落到 unregistered 清单，由 --fallback 决定怎么填。

用法:
  python grid_to_map.py --grid .tmp/rom_city_grid_v2.csv --out .tmp/xuzhou_gen.json \
      --map-id xuzhou --name 徐州城 --row-min 18 --row-max 85 --fallback .
"""

import argparse
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TILES_JSON = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"


def load_back_map():
    """(tileValue, palette) -> 字符"""
    data = json.loads(TILES_JSON.read_text(encoding="utf-8"))
    items = data if isinstance(data, list) else list(data.values())
    back = {}
    for v in items:
        if not isinstance(v, dict):
            continue
        tv = v.get("tileValue")
        pal = v.get("palette")
        ch = v.get("tile")
        if not tv or ch is None or pal is None or pal < 0:
            continue
        back[(tv.upper(), pal)] = ch
    return back


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--grid", required=True, help="stitch.py 输出的 CSV (row,col,tile,pal_group)")
    ap.add_argument("--out", required=True, help="输出地图 JSON")
    ap.add_argument("--map-id", required=True)
    ap.add_argument("--name", default="")
    ap.add_argument("--row-min", type=int, default=None, help="裁剪起始绝对行（含）")
    ap.add_argument("--row-max", type=int, default=None, help="裁剪结束绝对行（含）")
    ap.add_argument("--col-max", type=int, default=None, help="裁剪结束绝对列（含）；NES 常需裁掉 cols 30-31 滚动沟")
    ap.add_argument("--fallback", default=".", help="未登记格的填充字符")
    ap.add_argument("--miss-report", default=None, help="未登记 (tile,pal) 统计输出路径")
    args = ap.parse_args()

    back = load_back_map()
    print(f"[grid_to_map] 反查表 {len(back)} 条")

    cells = {}
    with open(args.grid, "r", encoding="utf-8-sig") as f:
        for row in csv.DictReader(f):
            r = int(row["row"])
            c = int(row["col"])
            cells[(r, c)] = (row["tile"].upper(), row["pal_group"].strip())

    if not cells:
        raise SystemExit("网格为空")

    rows = sorted({k[0] for k in cells})
    cols = sorted({k[1] for k in cells})
    r0 = args.row_min if args.row_min is not None else rows[0]
    r1 = args.row_max if args.row_max is not None else rows[-1]
    r0 = max(r0, rows[0])
    r1 = min(r1, rows[-1])
    c0, c1 = cols[0], cols[-1]
    if args.col_max is not None:
        c1 = min(c1, args.col_max)
    H = r1 - r0 + 1
    W = c1 - c0 + 1
    print(f"[grid_to_map] 裁剪 行 {r0}..{r1} ({H}) x 列 {c0}..{c1} ({W})")

    miss = {}
    tile_rows = []
    for r in range(r0, r1 + 1):
        line = []
        for c in range(c0, c1 + 1):
            tv, gs = cells.get((r, c), (".", "g0"))
            pal = int(gs[1:]) if gs.startswith("g") else 0
            ch = back.get((tv, pal))
            if ch is None:
                key = f"{tv}/{gs}"
                miss[key] = miss.get(key, 0) + 1
                ch = args.fallback
            line.append(ch)
        tile_rows.append("".join(line))

    total = H * W
    miss_n = sum(miss.values())
    print(f"[grid_to_map] 命中 {total - miss_n}/{total} = {(total-miss_n)/total*100:.2f}%  未登记 {len(miss)} 种")

    out_data = {
        "id": args.map_id,
        "name": args.name or args.map_id,
        "isWorld": False,
        "view": {"zoom": 1.0},
        "w": W,
        "h": H,
        "tiles": tile_rows,
        "spawn": {"x": W // 2, "y": H // 2},
        "npcs": [],
        "exits": [],
        "triggers": [],
        "encounters": [],
        "chests": [],
    }
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    outp.write_text(json.dumps(out_data, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[grid_to_map] -> {outp}")

    if args.miss_report:
        mr = sorted(miss.items(), key=lambda kv: -kv[1])
        mp = Path(args.miss_report)
        mp.parent.mkdir(parents=True, exist_ok=True)
        with open(mp, "w", encoding="utf-8", newline="") as f:
            w = csv.writer(f)
            w.writerow(["tile_pal", "count"])
            for k, v in mr:
                w.writerow([k, v])
        print(f"[grid_to_map] 未登记清单 -> {mp} ({len(mr)} 种)")


if __name__ == "__main__":
    main()
