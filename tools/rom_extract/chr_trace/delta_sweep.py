#!/usr/bin/env python3
"""CL-220b: source-offset delta sweep with the ink-aware metric.

The ROM's 1bpp upload path ($C63A) reads the first tile from source+1
($C63A starts at Y=1) while later tiles restart at Y=0 after $C626
advances the pointer by 8. This script tests whether a 1-byte source
delta (or other small deltas) raises the ink-aware seam agreement for the
bank $0E / $9400 1bpp hypothesis, and compares against a permutation null.

All seam/axis logic is the CL-220 corrected version (see axis_decide.py).
"""
import importlib.util
import random
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
prg = ROM.read_bytes()[16:]
NCOL, NROW = wmr.NCOL, wmr.NROW
world = wmr.World(str(ROM), axis="rom")


def q_index(axis, sx, sy):
    return 2 * sy + sx if axis == "rom" else 2 * sx + sy


def build_seams(axis):
    hs, vs = [], []
    for d in range(NCOL - 1):
        for f in range(NROW):
            for ur in range(8):
                a = world.unit_quads(d, f, 7, ur)
                b = world.unit_quads(d + 1, f, 0, ur)
                for sy in range(2):
                    hs.append((a[q_index(axis, 1, sy)], b[q_index(axis, 0, sy)]))
    for d in range(NCOL):
        for f in range(NROW - 1):
            for uc in range(8):
                a = world.unit_quads(d, f, uc, 7)
                b = world.unit_quads(d, f + 1, uc, 0)
                for sx in range(2):
                    vs.append((a[q_index(axis, sx, 1)], b[q_index(axis, sx, 0)]))
    return hs, vs


SEAMS = {a: build_seams(a) for a in ("rom", "hx-first")}
ALLNUM = sorted({n for d in range(NCOL) for f in range(NROW)
                 for uc in range(8) for ur in range(8)
                 for n in world.unit_quads(d, f, uc, ur)})


def source(bank, cpu, count=0x100, stride=8, delta=0):
    src = bank * 0x2000 + (cpu - 0x8000) + delta
    out = []
    for k in range(count):
        if stride == 16:
            out.append(bytes(prg[src + k * 16: src + k * 16 + 16]))
        else:
            out.append(bytes(prg[src + k * 8: src + k * 8 + 8]) + b"\x00" * 8)
    return out


def col(t, c):
    p0, p1 = t[:8], t[8:16]
    bit = 7 - c
    return [((p0[y] >> bit) & 1) | (((p1[y] >> bit) & 1) << 1) for y in range(8)]


def ink(mapping):
    res = {}
    for axis, (hs, vs) in SEAMS.items():
        h_ok = h_tot = v_ok = v_tot = 0
        for a, b in hs:
            for x, y in zip(col(mapping[a], 7), col(mapping[b], 0)):
                if x or y:
                    h_tot += 1
                    h_ok += (x == y)
        for a, b in vs:
            for x, y in zip(col(mapping[a], 0), col(mapping[b], 7)):
                if x or y:
                    v_tot += 1
                    v_ok += (x == y)
        res[axis] = (h_ok / max(h_tot, 1), v_ok / max(v_tot, 1))
    return res


def run(label, tiles, nulls=0):
    mapping = {n: tiles[n] for n in ALLNUM}
    r = ink(mapping)
    best = max((r[a][0] + r[a][1]) / 2 for a in r)
    print("%-46s rom h=%.4f v=%.4f | hx h=%.4f v=%.4f | best=%.4f"
          % (label, r["rom"][0], r["rom"][1], r["hx-first"][0], r["hx-first"][1], best))
    if nulls:
        rnd = random.Random(20261209)
        pool = list(mapping.values())
        vals = []
        for _ in range(nulls):
            perm = rnd.sample(pool, len(ALLNUM))
            rr = ink(dict(zip(ALLNUM, perm)))
            vals.append(max((rr[a][0] + rr[a][1]) / 2 for a in rr))
        vals.sort()
        print("%-46s NULL n=%d p50=%.4f p90=%.4f max=%.4f"
              % ("  permutation null", nulls, vals[len(vals)//2], vals[int(len(vals)*0.9)], vals[-1]))
    return best


for delta in range(0, 9):
    run("bank$0E $9400 1bpp delta=%d" % delta, source(0x0E, 0x9400, delta=delta))
run("bank$0E $9400 1bpp delta=0 (null)", source(0x0E, 0x9400), nulls=20)
for stride in (16,):
    for delta in range(0, 4):
        run("bank$0E $9400 2bpp delta=%d" % (delta, stride), source(0x0E, 0x9400, stride=stride, delta=delta))
