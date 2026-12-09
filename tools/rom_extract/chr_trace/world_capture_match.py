#!/usr/bin/env python3
"""CL-222: test the mesen_out/worldmap captures against the static world grid.

CL-222 proved (byte level) the quadrant order is TL,BL,TR,BR (q = 2*row+col),
which matches research/tunshi-fc/data tile-table.csv (quad_TL/quad_BL/quad_TR/
quad_BR) and tile_render.py renderer.

.tmp/mesen_out/worldmap/ holds captures whose meta says scroll=(0,288..304),
nt_y_bit=1, mirror=horizontal - the game was rendering a SCROLLED view of the
world map. If those frames are genuine world-map frames, their NT tile numbers
must equal the static grid tile numbers at the corresponding offset.

This script reads every capture under .tmp/mesen_out/worldmap/ and worldmap2/,
classifies the NT tile-number domain (world <=0x7F vs interior >=0x80), and for
world-domain captures slides the static grid (rom axis) to find the best match,
reporting ratio and offset.
"""
import importlib.util
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW


def build_grid():
    W = NCOL * 16
    H = NROW * 16
    grid = [[0] * W for _ in range(H)]
    for d in range(NCOL):
        for f in range(NROW):
            for uc in range(8):
                for ur in range(8):
                    rec = world.unit_quads(d, f, uc, ur)
                    for sub_y in range(2):
                        for sub_x in range(2):
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[2 * sub_y + sub_x]
    return grid


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


grid = build_grid()
print("static grid %dx%d" % (len(grid[0]), len(grid)))


def best_match(nt):
    H = len(grid)
    W = len(grid[0])
    nh = len(nt)
    nw = max(len(r) for r in nt)
    best = (0.0, 0, 0, 0, 0)
    for oy in range(max(1, H - nh + 1)):
        for ox in range(max(1, W - nw + 1)):
            ok = 0
            tot = 0
            for y in range(nh):
                gy = oy + y
                if gy >= H:
                    break
                gr = grid[gy]
                for x in range(min(nw, W - ox)):
                    tot += 1
                    if gr[ox + x] == nt[y][x]:
                        ok += 1
            if tot:
                r = ok / tot
                if r > best[0]:
                    best = (r, ok, tot, ox, oy)
    return best


for root in (ROOT / ".tmp" / "mesen_out" / "worldmap", ROOT / ".tmp" / "mesen_out" / "worldmap2"):
    if not root.is_dir():
        continue
    print()
    print("=== %s ===" % root.name)
    dirs = sorted(p for p in root.iterdir() if p.is_dir())
    for d in dirs:
        nt0 = d / "nt0.csv"
        if not nt0.exists():
            continue
        nt = read_nt(nt0)
        if not nt:
            continue
        vals = [v for row in nt for v in row]
        mx = max(vals)
        mn = min(vals)
        distinct = len(set(vals))
        meta = (d / "meta.txt").read_text(encoding="utf-8", errors="replace").strip()
        domain = "world" if mx <= 0x7F else ("interior" if mn >= 0x80 else "mixed")
        if domain != "world":
            print("  %-6s domain=%-8s min=%02X max=%02X distinct=%d  (%s)" % (d.name, domain, mn, mx, distinct, meta[:60]))
            continue
        b = best_match(nt)
        print("  %-6s domain=world    min=%02X max=%02X distinct=%d  best=%.4f (%d/%d) ox=%d oy=%d  | %s"
              % (d.name, mn, mx, distinct, b[0], b[1], b[2], b[3], b[4], meta[:60]))
