#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
npc_anchors.py —— 从 Mesen 采集帧的 OAM 反解 ROM 真值 NPC 站位（CL-214）。

原理：
1) NES OAM 每项 4 字节，顺序 = y, tile, attr, x；精灵绝对格 = (scroll_x + x - 8)/8,
   (scroll_y + y - 1)/8。玩家走动时其绝对格随帧变化，NPC 固定不动 →
   「在 ≥2 帧且 ≥2 个不同 scroll 中重复出现的绝对格」= 静态 NPC 证据。
2) 采集帧 NT（nt0.csv + nt0_attr.txt，attr 按 stitch.read_attr 的 240B 布局解色组）
   与候选地图逐格比对，自标定「绝对场景行 → 候选地图行」偏移（避免用坐标猜）。
3) 输出锚点 JSON（含 map_col/map_row 与精灵 tile 指纹），供地图接入与 NPC 落位使用。

用法:
  python npc_anchors.py --captures .tmp/mesen_out/cityboth \\
      --map rotk-myriad/data/maps/candidates/xuzhou_rom.json \\
      --out rotk-myriad/data/rom/city-npc-anchors.json

注意：--captures 指向 Mesen 采集产物（默认在 .tmp/，属中间产物）；输出 JSON 落 data/rom/ 为常驻资产。
"""

import argparse
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "rom_extract"))
import stitch  # noqa: E402
from grid_to_map import load_back_map  # noqa: E402


def read_frames(cap_dir):
    frames = []
    for p in sorted(Path(cap_dir).iterdir()):
        if not p.is_dir():
            continue
        meta_f = p / "meta.txt"
        oam_f = p / "oam.bin"
        if not meta_f.exists() or not oam_f.exists():
            continue
        meta = stitch.read_meta(meta_f)
        if not meta:
            continue
        sx, sy, _vv = meta
        frames.append({"name": p.name, "scroll_x": sx, "scroll_y": sy,
                       "oam": oam_f.read_bytes(), "dir": p})
    return frames


def sprite_cells(frame):
    """该帧可见精灵的绝对地图格 (col, scene_row) + tile + attr。"""
    out = []
    oam = frame["oam"]
    for i in range(len(oam) // 4):
        y, tile, attr, x = oam[i * 4], oam[i * 4 + 1], oam[i * 4 + 2], oam[i * 4 + 3]
        if y >= 240:
            continue
        col = (frame["scroll_x"] + x - 8) // 8
        row = (frame["scroll_y"] + y - 1) // 8
        out.append((col, row, tile, attr))
    return out


def calibrate_offset_by_nt(frames, map_tiles):
    """用采集帧 NT 内容与候选地图逐格比对，自标定行偏移。"""
    back = load_back_map()
    scores = defaultdict(int)
    totals = defaultdict(int)
    for f in frames:
        if f["scroll_y"] % 8 != 0:
            continue
        nt_f = f["dir"] / "nt0.csv"
        attr_f = f["dir"] / "nt0_attr.txt"
        if not nt_f.exists() or not attr_f.exists():
            continue
        nt = stitch.read_nt(nt_f)
        attr = stitch.read_attr(attr_f)
        top = f["scroll_y"] // 8
        for r in range(min(stitch.SCREEN_ROWS, len(nt))):
            recon = []
            for c in range(30):
                tv = "%02X" % nt[r][c]
                pal = attr[r][c] if r < len(attr) and c < len(attr[r]) else 0
                recon.append(back.get((tv, pal), "?"))
            abs_row = top + r
            for off in range(-len(map_tiles), len(map_tiles) + 1):
                mr = abs_row - off
                if 0 <= mr < len(map_tiles) and len(map_tiles[mr]) >= 30:
                    same = sum(1 for c in range(30) if map_tiles[mr][c] == recon[c])
                    scores[off] += same
                    totals[off] += 30
    ranked = sorted(scores.items(), key=lambda kv: -kv[1])
    if not ranked:
        return 0, 0.0, 0.0
    best_off = ranked[0][0]
    second = ranked[1][0] if len(ranked) > 1 else None
    best_ratio = scores[best_off] / totals[best_off] if totals[best_off] else 0.0
    second_ratio = (scores[second] / totals[second]) if second is not None and totals[second] else 0.0
    return best_off, best_ratio, second_ratio


def cluster(cells):
    """把精灵格聚成角色。

    角色在 FC 里恒为 2 列宽（2x2 或 2x4 精灵矩阵），故先按「同一行内相邻两列」配对成列带，
    再把同一列带的多行合并成一个角色；只剩单列的（被屏边裁切）单独登记。
    """
    rows = defaultdict(list)
    for (c, r) in cells.keys():
        rows[r].append(c)
    band_rows = defaultdict(set)
    for r, cols in rows.items():
        cols = sorted(cols)
        i = 0
        while i < len(cols):
            if i + 1 < len(cols) and cols[i + 1] == cols[i] + 1:
                band_rows[(cols[i], cols[i + 1])].add(r)
                i += 2
            else:
                band_rows[(cols[i], cols[i])].add(r)
                i += 1
    out = []
    for band, band_row_set in band_rows.items():
        members = sorted((c, r) for (c, r) in cells.keys()
                         if c in band and r in band_row_set)
        if not members:
            continue
        tiles = sorted({t for m in members for t in cells[m]["tiles"].keys()})
        out.append({"col": band[0], "col_end": band[1],
                    "row": min(m[1] for m in members), "row_end": max(m[1] for m in members),
                    "tiles": tiles,
                    "cells": [{"col": m[0], "row": m[1], "tiles": sorted(cells[m]["tiles"].keys())}
                              for m in members]})
    out.sort(key=lambda a: (a["row"], a["col"]))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--captures", required=True, help="Mesen 采集帧目录（每帧含 meta.txt + oam.bin + nt0.csv）")
    ap.add_argument("--map", required=True, help="候选地图 JSON（用于行偏移自标定）")
    ap.add_argument("--out", required=True, help="锚点输出 JSON")
    ap.add_argument("--min-frames", type=int, default=2, help="判定静态 NPC 的最少出现帧数")
    ap.add_argument("--scene", default="", help="采集场景名（如 xuzhou_palace / xuzhou_city），写入产物便于溯源")
    ap.add_argument("--scene-note", default="", help="场景判读备注（证据口径）")
    args = ap.parse_args()

    frames = read_frames(args.captures)
    aligned = [f for f in frames if f["scroll_y"] % 8 == 0]
    print(f"[npc_anchors] 帧 {len(frames)}，8 对齐可用 {len(aligned)}")

    map_json = json.loads(Path(args.map).read_text(encoding="utf-8"))
    map_tiles = map_json["tiles"]
    off, best_ratio, second_ratio = calibrate_offset_by_nt(frames, map_tiles)
    print(f"[npc_anchors] 行偏移自标定 = {off}（NT 比对匹配率 {best_ratio*100:.1f}%，次优 {second_ratio*100:.1f}%）")

    occ = defaultdict(lambda: {"tiles": defaultdict(int), "frames": set(), "scrolls": set()})
    for f in aligned:
        for (c, r, tile, attr) in sprite_cells(f):
            k = (c, r)
            occ[k]["tiles"][tile] += 1
            occ[k]["frames"].add(f["name"])
            occ[k]["scrolls"].add(f["scroll_y"])

    static = {k: v for k, v in occ.items()
              if len(v["frames"]) >= args.min_frames and len(v["scrolls"]) >= 2}
    single = {k: v for k, v in occ.items() if k not in static}
    print(f"[npc_anchors] 静态精灵格 {len(static)}（跨 ≥{args.min_frames} 帧且 ≥2 scroll）")

    anchors = cluster(static)
    unconfirmed = cluster(single)
    for a in anchors:
        a["map_col"] = a["col"]
        a["map_row"] = a["row"] - off
        a["map_row_end"] = a["row_end"] - off
        a["map_cells"] = [{"col": c["col"], "row": c["row"] - off} for c in a["cells"]]
    for a in unconfirmed:
        a["map_col"] = a["col"]
        a["map_row"] = a["row"] - off
        a["map_row_end"] = a["row_end"] - off

    out = {
        "source": "Mesen 采集帧 OAM 直读（y,tile,attr,x）+ 采集帧 NT 内容自标定行偏移",
        "scene": args.scene,
        "scene_note": args.scene_note,
        "captures": args.captures,
        "map": args.map,
        "frames_total": len(frames),
        "frames_aligned": len(aligned),
        "scene_row_offset": off,
        "nt_match_ratio": round(best_ratio, 4),
        "nt_match_ratio_second": round(second_ratio, 4),
        "note": "静态站位=跨帧跨 scroll 重复出现的精灵格；unconfirmed=仅单帧出现（含玩家行走帧），身份待证",
        "anchors": anchors,
        "unconfirmed": unconfirmed,
    }
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    outp.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[npc_anchors] -> {outp}（静态站位簇 {len(anchors)}，单帧簇 {len(unconfirmed)}）")
    for a in anchors:
        print(f"  静态 NPC col={a['map_col']}..{a['col_end']} row={a['map_row']}..{a['map_row_end']} tiles={a['tiles']}")


if __name__ == "__main__":
    main()
