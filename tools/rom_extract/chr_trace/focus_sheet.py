#!/usr/bin/env python3
"""CL-223: focused contact sheet of the four most promising chapter-1 candidates.

Codex could not load the 13-cell sheet (attachment hang), so we render only the
candidates that matter for chapter 1 (00/01 = the 48-capture battle pair,
07 = the lone battle block, 11 = the 8-tile city group) at large scale, 4 cells
only. Smaller sheets load reliably.
"""
import importlib.util
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("ctm", ROOT / "tools" / "rom_extract" / "chr_trace" / "char_tile_map.py")
ctm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ctm)

OUT = ROOT / ".tmp" / "enemy-candidates"
WANT = [0, 1, 7, 11]
SC = 8
PAD = 12
cellw = 16 * SC + PAD
cellh = 32 * SC + PAD
sheet = Image.new("RGB", (len(WANT) * cellw, cellh), (24, 24, 32))
for col, i in enumerate(WANT):
    sig, info, names = ctm.items[i]
    img = ctm.render(info["tiles"], info["pal"], info["block"], scale=SC)
    sheet.paste(img, (col * cellw + PAD // 2, PAD // 2))
    print("%02d tiles=%s captures=%d stem=%s" % (i, " ".join("%02X" % t for t in sig[0]), len(info["stems"]), info["stem"]))
p = OUT / "focus-battle-candidates.png"
sheet.save(p)
print("focus sheet -> %s (%dx%d)" % (p, sheet.width, sheet.height))
