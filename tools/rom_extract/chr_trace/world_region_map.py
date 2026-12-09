#!/usr/bin/env python3
"""CL-222: cut ROM-truth chapter map candidates out of the static world grid.

With the axis settled (rom = q = 2*row+col, byte-level) and the layout proven
real, the static grid can now serve as ROM truth for MAP LAYOUT even though the
CHR source (pixel art) is still open: the grid tells us WHICH tile number sits
where; tiles.json tells us which registered character carries that number.

This script:
  1) builds the 128x32 cell grid of tile numbers;
  2) maps tile numbers -> registered characters via tiles.json (tileValue);
  3) reports the numbers that have NO registered character (gaps);
  4) finds the largest connected walkable regions and emits them as candidate
     chapter map JSONs (chars, not pixels) with a provenance note.

The output is a LAYOUT-truth candidate, not a final asset: the CHR art still
needs the runtime capture, and the gameplay anchors (spawn/exit/trigger) must be
re-anchored onto whatever region each chapter actually uses.
"""
import importlib.util
import json
from collections import Counter, deque
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
MAPS = ROOT / "rotk-myriad" / "data" / "maps"
TILES = ROOT / "rotk-myriad" / "data" / "assets" / "tiles.json"
OUT = MAPS / "candidates"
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
        n = int(tv, 16)
    except ValueError:
        continue
    num2char.setdefault(n, ch)

world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

cellnums = []
for f in range(NROW):
    row = []
    for d in range(NCOL):
        counts = Counter()
        for uc in range(8):
            for ur in range(8):
                for q in range(4):
                    counts[world.unit_quads(d, f, uc, ur)[q]] += 1
        row.append(counts.most_common(1)[0][0])
    cellnums.append(row)

allnums = Counter(v for row in cellnums for v in row)
print("cell-level tile numbers: %d distinct" % len(allnums))
print("top: %s" % " ".join("%02X:%d" % (n, c) for n, c in allnums.most_common(12)))
have = [n for n in allnums if n in num2char]
miss = [n for n in allnums if n not in num2char]
print("numbers with a registered character: %d/%d" % (len(have), len(allnums)))
print("MISSING (no character registered): %s" % " ".join("%02X" % n for n in sorted(miss)))

# how much area do the missing numbers cover?
total = sum(allnums.values())
missarea = sum(allnums[n] for n in miss)
print("area covered by missing numbers: %d/%d cells (%.1f%%)" % (missarea, total, 100.0 * missarea / total))
print()

print("=== registered character for each distinct number (cell level) ===")
for n, c in sorted(allnums.items(), key=lambda kv: -kv[1]):
    ch = num2char.get(n)
    print("  %02X  %-5s %6d cells (%.2f%%)" % (n, ch if ch else "MISS", c, 100.0 * c / total))
