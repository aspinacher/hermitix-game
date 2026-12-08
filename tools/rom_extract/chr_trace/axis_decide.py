#!/usr/bin/env python3
"""CL-220 final: correct axis decision (CHR-source independent).

Correctness fixes over the previous attempts:
  * a 16x16 unit holds 2x2 CHR tiles, so a seam must be compared per
    within-unit sub-row / sub-column (the earlier scripts compared only
    one tile row per unit row and used a wrong ur<4 threshold);
  * the axis must be applied to the record index q, exactly as the renderer
    does: rom -> q = 2*sub_y + sub_x, hx-first -> q = 2*sub_x + sub_y;
  * structural (CHR number) comparison uses the SAME sample set for both
    axes (no content filter), so the two numbers are comparable.
"""
import importlib.util
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
NCOL, NROW = wmr.NCOL, wmr.NROW
world = wmr.World(str(ROM), axis="rom")

def q_index(axis, sub_x, sub_y):
    return 2 * sub_y + sub_x if axis == "rom" else 2 * sub_x + sub_y

def seams(axis):
    """yield (tileA, tileB, kind) for every touching-quadrant pair"""
    for d in range(NCOL - 1):
        for f in range(NROW):
            for ur in range(8):
                a = world.unit_quads(d, f, 7, ur)
                b = world.unit_quads(d + 1, f, 0, ur)
                for sub_y in range(2):
                    yield a[q_index(axis, 1, sub_y)], b[q_index(axis, 0, sub_y)], "h"
    for d in range(NCOL):
        for f in range(NROW - 1):
            for uc in range(8):
                a = world.unit_quads(d, f, uc, 7)
                b = world.unit_quads(d, f + 1, uc, 0)
                for sub_x in range(2):
                    yield a[q_index(axis, sub_x, 1)], b[q_index(axis, sub_x, 0)], "v"

def structural(axis):
    hs = ht = vs = vt = 0
    for ta, tb, kind in seams(axis):
        if kind == "h":
            ht += 1
            hs += (ta == tb)
        else:
            vt += 1
            vs += (ta == tb)
    return hs / ht, vs / vt, hs, ht, vs, vt

print("sample set identical for both axes (structural, no content filter)")
for axis in ("rom", "hx-first"):
    h, v, hs, ht, vs, vt = structural(axis)
    print("  axis=%-8s h=%.4f (%d/%d) v=%.4f (%d/%d) mean=%.4f"
          % (axis, h, hs, ht, v, vs, vt, (h + v) / 2))
