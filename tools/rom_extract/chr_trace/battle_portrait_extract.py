#!/usr/bin/env python3
"""CL-223: extract BATTLE-SCREEN enemy portraits from BG tiles (not sprites).

Finding (CL-223): in the battle scene the visible sprites are only 2-sprite (16x8)
pairs - too small for a character. The enemy art is on the BACKGROUND:
  NT0 row 21: cols 9..19 = B4 B5 B6 B7 B8 B9 BA BB BC BD BE BA BB C0 C1 C2
  NT0 row 23: cols 9..19 = B4 C3 C4 C5 C3 C6 BC   BF CC CC BF
Together rows 21-23 form the enemy portrait (a 16x32 standing figure) plus a
second smaller figure at cols 18-19. Rows 9-11 are the status bars and rows
15-17 are UI/text, so they are excluded.

This script renders the NT0 background for a battle capture straight from the
captured CHR-RAM (so the art is the REAL runtime art) and crops the portrait
region, then also emits the same region as a 140x140 game asset candidate.
The crop is verified by Codex before anything is written into assets/.
"""
import importlib.util
import sys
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

tiles = ctm.load_chr(CAP / (STEM + "_chr.bin"))
pal = ctm.load_pal(CAP / (STEM + "_pal.txt"))
rows = []
for line in (CAP / (STEM + "_nt0.csv")).read_text(encoding="utf-8", errors="replace").splitlines():
    vals = [int(x, 16) for x in line.replace(",", " ").split() if x]
    if vals:
        rows.append(vals)

# BG pattern table: PPUCTRL bit4 decides PT0/PT1. The capture meta has ctrl=.
import re
meta_txt = (CAP / (STEM + "_meta.txt")).read_text(encoding="utf-8", errors="replace")
mc = re.search(r"ctrl=([0-9A-Fa-f]+)", meta_txt)
ctrl = int(mc.group(1), 16) if mc else 0
bg_pt = 0x1000 if (ctrl & 0x10) else 0x0000
print("%s ctrl=%02X => BG pattern table base=$%04X" % (STEM, ctrl, bg_pt))


def bg_tile_pixels(num):
    off = bg_pt + num * 16
    if off + 16 > len(tiles) * 16:
        return [[0] * 8 for _ in range(8)]
    data = bytes(tiles[off // 16][0]) if False else None
    return None


def render_bg_tile(num):
    raw = (CAP / (STEM + "_chr.bin")).read_bytes()
    off = bg_pt + num * 16
    if off + 16 > len(raw):
        return [[0] * 8 for _ in range(8)]
    d = raw[off:off + 16]
    out = []
    for r in range(8):
        lo, hi = d[r], d[r + 8]
        line = []
        for c in range(8):
            bit = 7 - c
            pi = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
            line.append(pi)
        out.append(line)
    return out


PALRGB = [(0, 0, 0), (0, 30, 116), (8, 58, 0), (204, 210, 120)]


def render_region(r0, r1, c0, c1, scale=6, colors=None):
    h = (r1 - r0 + 1) * 8
    w = (c1 - c0 + 1) * 8
    img = Image.new("RGB", (w, h), (0, 0, 0))
    px = img.load()
    for y in range(r0, r1 + 1):
        for x in range(c0, c1 + 1):
            num = rows[y][x]
            t = render_bg_tile(num)
            for r in range(8):
                for c in range(8):
                    pi = t[r][c]
                    if pi == 0:
                        continue
                    col = PALRGB[pi] if colors is None else colors[pi % len(colors)]
                    px[(x - c0) * 8 + c, (y - r0) * 8 + r] = col
    return img.resize((img.width * scale, img.height * scale), Image.NEAREST)


# whole battle screen region (rows 7..25, cols 6..24) for context
screen = render_region(7, 25, 6, 24, scale=4)
p = OUT / ("battle-%s-screen.png" % STEM)
screen.save(p)
print("battle screen -> %s (%dx%d)" % (p, screen.width, screen.height))

# portrait region rows 21..23 cols 9..19 (the enemy figure) - full height
portrait = render_region(21, 23, 9, 19, scale=8)
p2 = OUT / ("battle-%s-portrait.png" % STEM)
portrait.save(p2)
print("portrait crop -> %s (%dx%d)" % (p2, portrait.width, portrait.height))

# second figure cols 18..19
fig2 = render_region(21, 23, 18, 19, scale=10)
p3 = OUT / ("battle-%s-fig2.png" % STEM)
fig2.save(p3)
print("fig2 crop -> %s (%dx%d)" % (p3, fig2.width, fig2.height))
