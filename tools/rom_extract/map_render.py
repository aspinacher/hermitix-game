#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
map_render.py —— 把 Godot 地图 JSON 的 tiles 渲染成整图 PNG（便于与原版截图逐段比对）。

用途：ROM 真值候选图接入现役前，先出整图预览，确认「哪段是宫殿走廊 / 哪段是市区」，
并给 NPC/触发点落位提供可视依据。

用法:
  python map_render.py --map rotk-myriad/data/maps/candidates/xuzhou_rom.json \\
      --out .tmp/xuzhou_rom_preview.png --cell 15

注意：地图字符 → (tileValue,palette) 是多对一（grid_to_map 反查表按字符折叠），
故同字符可能有多种瓦片变体，本工具取首个登记项渲染，属预览用途。
"""

import argparse
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
TILES_JSON = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"
GAME_ROOT = ROOT / "rotk-myriad"


def load_char_paths():
    data = json.loads(TILES_JSON.read_text(encoding="utf-8"))
    items = data if isinstance(data, list) else list(data.values())
    out = {}
    for v in items:
        if not isinstance(v, dict):
            continue
        ch = v.get("tile")
        path = v.get("path")
        if not ch or not path or ch in out:
            continue
        out[ch] = GAME_ROOT / path
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--map", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--cell", type=int, default=15, help="每格输出像素（默认 15=60 原图缩 1/4）")
    args = ap.parse_args()

    m = json.loads(Path(args.map).read_text(encoding="utf-8"))
    rows = m["tiles"]
    char_paths = load_char_paths()
    W = len(rows[0])
    H = len(rows)
    canvas = Image.new("RGB", (W * args.cell, H * args.cell), (0, 0, 0))
    missing = {}
    for r, row in enumerate(rows):
        for c, ch in enumerate(row):
            p = char_paths.get(ch)
            if p is None or not p.exists():
                missing[ch] = missing.get(ch, 0) + 1
                continue
            tile = Image.open(p).convert("RGB").resize((args.cell, args.cell), Image.NEAREST)
            canvas.paste(tile, (c * args.cell, r * args.cell))
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(outp)
    print(f"[map_render] {args.map} → {outp}（{W}x{H} 格，cell={args.cell}px）")
    if missing:
        print("[map_render] 缺贴图字符：" + ", ".join(f"{k}x{v}" for k, v in sorted(missing.items())))
    else:
        print("[map_render] 全部字符均有登记贴图")


if __name__ == "__main__":
    main()
