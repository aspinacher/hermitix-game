#!/usr/bin/env python3
"""CL-223: split a battle-scene capture into individual characters + focus sheet.

batch_final/p0_f01200 (frame 1200, vis=28) is the FIRST battle scene of the
opening chain (chapter 1 opens with the 纪灵 encounter). Its visible tiles are
26 unknown ones: 26-29 36-37 4F-54 7E-8D - the best lead for the named enemies.

This script renders the individual characters of one capture as a small sheet
(<=8 cells, which Codex loads reliably) with their tile ids, so the enemy
silhouettes can be judged by image.
"""
import importlib.util
import re
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".tmp" / "enemy-candidates"
OUT.mkdir(parents=True, exist_ok=True)

spec = importlib.util.spec_from_file_location("ctm", ROOT / "tools" / "rom_extract" / "chr_trace" / "char_tile_map.py")
ctm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ctm)

CAP = ROOT / ".workbuddy" / "tools" / "out" / "batch_final"
STEM = "p0_f01200"
meta = CAP / (STEM + "_meta.txt")
txt = meta.read_text(encoding="utf-8", errors="replace")
m = re.search(r"^oam=([0-9a-fA-F]+)\s*$", txt, re.M)
oam = bytes.fromhex(m.group(1))
sprs = [(oam[i], oam[i + 1], oam[i + 2], oam[i + 3]) for i in range(0, 256, 4)]
sprs = [s for s in sprs if s[0] < 240 and s[1] != 0xFF]
tiles = ctm.load_chr(CAP / (STEM + "_chr.bin"))
pal = ctm.load_pal(CAP / (STEM + "_pal.txt"))

chars = ctm.split_characters(sprs)
print("%s: %d visible sprites, %d character blocks" % (STEM, len(sprs), len(chars)))
for i, blk in enumerate(chars):
    xs = sorted(set(s[3] for s in blk))
    ys = sorted(set(s[0] for s in blk))
    print("  %02d tiles=%-26s x=%s y=%s sprites=%d"
          % (i, " ".join("%02X" % s[1] for s in sorted(blk, key=lambda v: (v[0], v[3]))),
             ",".join(str(x) for x in xs), ",".join(str(y) for y in ys), len(blk)))

COLS = min(8, len(chars))
SC = 5
PAD = 10
cellw = 16 * SC + PAD
cellh = 32 * SC + PAD
rows = (len(chars) + COLS - 1) // COLS
sheet = Image.new("RGB", (COLS * cellw, rows * cellh), (24, 24, 32))
for i, blk in enumerate(chars):
    img = ctm.render(tiles, pal, blk, scale=SC)
    sheet.paste(img, ((i % COLS) * cellw + PAD // 2, (i // COLS) * cellh + PAD // 2))
p = OUT / ("battle-%s-chars.png" % STEM)
sheet.save(p)
print("sheet -> %s (%dx%d, %d chars)" % (p, sheet.width, sheet.height, len(chars)))
