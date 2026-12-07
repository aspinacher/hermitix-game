#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
semantics.py —— 给缝合网格补语义层：spawn / exits 自动布局

问题：stitch 出来的网格只有瓦片，没有「哪里能生、哪里能出口」的语义。
手工挑坐标会踩到不可通行孤岛（CL-202 实测：selftest 4 项门禁失败）。

做法：连通域分析 → 只在最大连通域内布局，保证 spawn 与 exits 互相可达。

用法:
  python semantics.py --map .tmp/xuzhou_gen.json \
      --tiles-json rotk-myriad/data/assets/tiles.json \
      --out .tmp/xuzhou_with_sem.json
"""

import argparse
import json
from collections import deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load_blocked(tiles_json):
    data = json.loads(Path(tiles_json).read_text(encoding="utf-8"))
    items = data if isinstance(data, list) else list(data.values())
    blocked, walkable = set(), set()
    for v in items:
        if not isinstance(v, dict) or not v.get("tile"):
            continue
        ch = v["tile"]
        if v.get("blocked") is True:
            blocked.add(ch)
        else:
            walkable.add(ch)
    return blocked, walkable


def components(tiles, walkable, H, W):
    """4-邻接连通域，返回 list[list[(y,x)]]，按大小降序"""
    seen = [[False] * W for _ in range(H)]
    comps = []
    for y in range(H):
        for x in range(W):
            if seen[y][x] or tiles[y][x] not in walkable:
                continue
            q = deque([(y, x)])
            seen[y][x] = True
            cells = []
            while q:
                cy, cx = q.popleft()
                cells.append((cy, cx))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < H and 0 <= nx < W and not seen[ny][nx] and tiles[ny][nx] in walkable:
                        seen[ny][nx] = True
                        q.append((ny, nx))
            comps.append(cells)
    comps.sort(key=len, reverse=True)
    return comps


def pick_spawn(main_cells, H, W):
    """主连通域里最靠南、且靠近中心列的格 = 玩家默认出生点（原作南通道入城）"""
    cx = W / 2.0
    best, best_key = None, None
    for (y, x) in main_cells:
        # 优先级: 行号最大（最南） > 距中心列最近
        key = (y, -abs(x - cx))
        if best_key is None or key > best_key:
            best, best_key = (x, y), key
    return best


def pick_edge_exits(main_cells, H, W, spawn):
    """在连通域与地图边缘相邻的格上找出口：
    - 北边缘（y 最小）→ 通常通往宫殿/建筑
    - 南边缘（y 最大）→ 通常通往城门外
    """
    main = set(main_cells)
    north, south = [], []
    min_y = min(y for y, _ in main_cells)
    max_y = max(y for y, _ in main_cells)
    for (y, x) in main_cells:
        if y == min_y:
            north.append((x, y))
        if y == max_y:
            south.append((x, y))
    # 取各自最靠近中心列的
    cx = W / 2.0
    north.sort(key=lambda p: abs(p[0] - cx))
    south.sort(key=lambda p: abs(p[0] - cx))
    return (north[0] if north else None), (south[0] if south else None)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--map", required=True, help="grid_to_map.py 输出的地图 JSON")
    ap.add_argument("--tiles-json", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--exit-north-map", default="xuzhou_palace")
    ap.add_argument("--exit-south-map", default="world1")
    ap.add_argument("--exit-north-x", type=int, default=14)
    ap.add_argument("--exit-north-y", type=int, default=56)
    ap.add_argument("--exit-south-x", type=int, default=7)
    ap.add_argument("--exit-south-y", type=int, default=8)
    args = ap.parse_args()

    mp = json.loads(Path(args.map).read_text(encoding="utf-8"))
    tiles = mp["tiles"]
    H, W = len(tiles), len(tiles[0])
    blocked, walkable = load_blocked(args.tiles_json)
    print(f"[semantics] {W}x{H}, blocked 字符 {len(blocked)}, walkable 字符 {len(walkable)}")

    comps = components(tiles, walkable, H, W)
    print(f"[semantics] 连通域 {len(comps)} 个, 最大 {len(comps[0])} 格")
    if len(comps) > 1:
        print(f"[semantics] 次大 {len(comps[1])} 格 — spawn/exits 只放最大域内以保证互通")

    main_cells = comps[0]
    spawn = pick_spawn(main_cells, H, W)
    north, south = pick_edge_exits(main_cells, H, W, spawn)
    print(f"[semantics] spawn = {spawn}")
    print(f"[semantics] 北缘出口候选 = {north}")
    print(f"[semantics] 南缘出口候选 = {south}")

    exits = []
    if north:
        exits.append({
            "x": north[0], "y": north[1],
            "toMap": args.exit_north_map,
            "toX": args.exit_north_x, "toY": args.exit_north_y,
        })
    if south:
        exits.append({
            "x": south[0], "y": south[1],
            "toMap": args.exit_south_map,
            "toX": args.exit_south_x, "toY": args.exit_south_y,
        })

    mp["spawn"] = {"x": spawn[0], "y": spawn[1]}
    mp["exits"] = exits
    # npcs/triggers 位置若落在不可通行格，清空重排（当前生成地图没有，保险起见）
    for n in mp.get("npcs", []):
        if tiles[n["y"]][n["x"]] not in walkable:
            print(f"[semantics] 警告: NPC {n.get('name')} 落在不可通行格 ({n['x']},{n['y']})")

    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    outp.write_text(json.dumps(mp, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[semantics] -> {outp}")
    print(f"[semantics] spawn={mp['spawn']} exits={len(exits)} 个")


if __name__ == "__main__":
    main()
