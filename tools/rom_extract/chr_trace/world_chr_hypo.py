#!/usr/bin/env python3
"""CL-222: test the world-map CHR source hypothesis.

Facts:
  * the tile table (research/tunshi-fc/data tile-table.csv) gives each 16x16
    metatile as FOUR CHR-RAM tile indices in the order TL,BL,TR,BR;
  * those indices span 0..218 (219 distinct) - the world map draws from a CHR
    page of about 256 tiles;
  * CL-220 byte-level: the world-map scene chain is
        $EC42/$D0A4 -> JSR $DF93 -> JSR $DFA6 -> ... -> JSR $DAA6
    where $DF93 = bank $0E / CPU $9400 / mode 1 (1bpp) / 128 tiles -> PT1 $1000-$17FF
    and $DFA6 = mode 0 (2bpp) / 128 tiles -> $1800-$1FFF.

HYPOTHESIS H_world_chr: the world map CHR page is the concatenation of the
$DF93 page (1bpp, 128 tiles) and the $DFA6 page (2bpp, 128 tiles), and the
tile-table quadrant index refers to the first page for 0..127 and the second
page for 128..255.

This script prints the byte-level facts needed to test that hypothesis:
the $DF93 source bytes, how many used quadrant indices exceed 127 (i.e. need a
second page), and the index distribution.
"""
import csv
import collections
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
TT = ROOT / "research" / "tunshi-fc" / "数据表" / "maps" / "tile-table.csv"
OUT = ROOT / ".tmp" / "world-chr"
OUT.mkdir(parents=True, exist_ok=True)

raw = ROM.read_bytes()
PRG = raw[0x10:]
DF93_BANK = 0x0E
DF93_CPU = 0x9400
DF93_STRIDE = 8
DF93_COUNT = 128


def df93_tiles():
    out = []
    base = DF93_BANK * 0x2000 + (DF93_CPU - 0x8000)
    for i in range(DF93_COUNT):
        p = base + i * DF93_STRIDE
        out.append(PRG[p:p + DF93_STRIDE])
    return out


rows = list(csv.DictReader(open(TT, encoding="utf-8-sig")))
print("tile-table rows: %d" % len(rows))
quads = {}
for r in rows:
    g = int(r["group_1D"])
    t = int(r["tile_index"])
    quads[(g, t)] = (int(r["quad_TL"]), int(r["quad_BL"]), int(r["quad_TR"]), int(r["quad_BR"]))
used = set()
for k, v in quads.items():
    used.update(v)
print("quadrant CHR indices used: %d distinct, range %d..%d" % (len(used), min(used), max(used)))
print()

tiles = df93_tiles()
print("$DF93 source bytes (bank $0E / CPU $9400 / mode1 / stride8):")
print("  tile 0: %s" % tiles[0].hex(" "))
print("  tile 1: %s" % tiles[1].hex(" "))
print("  all-zero tiles: %d/128" % sum(1 for t in tiles if not any(t)))
print()

over = [v for v in used if v > 127]
print("quadrant indices > 127 (need a SECOND CHR page): %d distinct, range %d..%d"
      % (len(over), min(over), max(over)))
print("  sample: %s" % " ".join(str(v) for v in sorted(over)[:24]))
print()

hist = collections.Counter()
for v in used:
    hist[v // 32 * 32] += 1
print("index histogram by 32-block:")
for k in sorted(hist):
    print("  %3d..%3d : %d" % (k, k + 31, hist[k]))
