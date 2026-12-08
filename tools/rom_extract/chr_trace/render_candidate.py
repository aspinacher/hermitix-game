#!/usr/bin/env python3
"""CL-221: render a map JSON (or runtime candidate) to PNG for visual review.

Uses the registered tile PNGs (rotk-myriad/assets/tiles/fc) so the picture shows
the actual art the game would draw, not a placeholder.

Usage: python render_candidate.py <map.json> <out.png> [--scale N]
"""
import json
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ASSETS = ROOT / "rotk-myriad" / "assets" / "tiles" / "fc"
TILES = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"


def main():
    src = Path(sys.argv[1])
    outp = Path(sys.argv[2])
    scale = 3
    if "--scale" in sys.argv:
        scale = int(sys.argv[sys.argv.index("--scale") + 1])
    d = json.loads(src.read_text(encoding="utf-8"))
    rows = d.get("tiles") or []
    tiles = json.loads(TILES.read_text(encoding="utf-8"))
    path_by_char = {}
    for t in tiles:
        ch = t.get("tile")
        p = t.get("path")
        if ch and p and p.startswith("assets/"):
            path_by_char[ch] = ROOT / "rotk-myriad" / p
    cell = 16
    img = Image.new("RGBA", (len(rows[0]) * cell, len(rows) * cell), (16, 16, 24, 255))
    missing = set()
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            p = path_by_char.get(ch)
            if p is None or not p.exists():
                missing.add(ch)
                continue
            tile = Image.open(p).convert("RGBA").resize((cell, cell), Image.NEAREST)
            img.alpha_composite(tile, (x * cell, y * cell))
    img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    outp.parent.mkdir(parents=True, exist_ok=True)
    img.save(outp)
    print("[render] %s -> %s (%dx%d, scale=%d)" % (src.name, outp, img.width, img.height, scale))
    if missing:
        print("[render] 无贴图的字符: %s" % " ".join(sorted(missing)))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
