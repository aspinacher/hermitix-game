#!/usr/bin/env python3
"""CL-220 ink-aware seam metric + null control.

The plain pixel-seam metric is inflated by sparse 1bpp tiles (mostly-zero
columns match by accident). This variant counts a seam pixel only when at
least one side of the seam has a non-zero colour index at that row, so
blank==blank no longer counts as agreement. A random-permutation null
shows how much of the score is explainable by chance.
"""
import importlib.util
import random
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
prg = ROM.read_bytes()[0x10:]
NCOL, NROW = wmr.NCOL, wmr.NROW
world = wmr.World(str(ROM), axis="rom")

def quad_map(rec, axis):
    if axis == "rom":
        return {"tl": rec[0], "tr": rec[1], "bl": rec[2], "br": rec[3]}
    return {"tl": rec[0], "tr": rec[2], "bl": rec[1], "br": rec[3]}

def build_seams(axis):
    hs, vs = [], []
    for d in range(NCOL - 1):
        for f in range(NROW):
            for ur in range(8):
                a = quad_map(world.unit_quads(d, f, 7, ur), axis)
                b = quad_map(world.unit_quads(d + 1, f, 0, ur), axis)
                hs.append(((a["tr"] if ur < 4 else a["br"]), (b["tl"] if ur < 4 else b["bl"])))
    for d in range(NCOL):
        for f in range(NROW - 1):
            for uc in range(8):
                a = quad_map(world.unit_quads(d, f, uc, 7), axis)
                b = quad_map(world.unit_quads(d, f + 1, uc, 0), axis)
                vs.append(((a["bl"] if uc < 4 else a["br"]), (b["tl"] if uc < 4 else b["tr"])))
    return hs, vs

SEAMS = {a: build_seams(a) for a in ("rom", "hx-first")}
ALLNUM = sorted({n for d in range(NCOL) for f in range(NROW) for uc in range(8) for ur in range(8) for n in world.unit_quads(d, f, uc, ur)})

def source(bank, cpu, count=0x100, stride=8):
    src = bank * 0x2000 + (cpu - 0x8000)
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

def ink_rates(mapping):
    res = {}
    for axis, (hs, vs) in SEAMS.items():
        h_ok = h_tot = v_ok = v_tot = 0
        for a, b in hs:
            pa, pb = col(mapping[a], 7), col(mapping[b], 0)
            for x, y in zip(pa, pb):
                if x or y:
                    h_tot += 1
                    h_ok += (x == y)
        for a, b in vs:
            pa, pb = col(mapping[a], 0), col(mapping[b], 7)
            for x, y in zip(pa, pb):
                if x or y:
                    v_tot += 1
                    v_ok += (x == y)
        res[axis] = (h_ok / max(h_tot, 1), v_ok / max(v_tot, 1), h_tot, v_tot)
    return res

def report(label, mapping, null_draws=0, seed=20261209):
    r = ink_rates(mapping)
    best = max((r[a][0] + r[a][1]) / 2 for a in r)
    print("%-34s rom h=%.4f v=%.4f | hx h=%.4f v=%.4f | best_mean=%.4f"
          % (label, r["rom"][0], r["rom"][1], r["hx-first"][0], r["hx-first"][1], best))
    if null_draws:
        rnd = random.Random(seed)
        pool_src = list(mapping.values())
        vals = []
        for _ in range(null_draws):
            perm = rnd.sample(pool_src, len(ALLNUM))
            rr = ink_rates(dict(zip(ALLNUM, perm)))
            vals.append(max((rr[a][0] + rr[a][1]) / 2 for a in rr))
        vals.sort()
        print("%-34s NULL n=%d min=%.4f p50=%.4f p90=%.4f max=%.4f"
              % ("  permutation null", null_draws, vals[0], vals[len(vals)//2], vals[int(len(vals)*0.9)], vals[-1]))
    return best

def map_from(bank, cpu, stride=8):
    src = source(bank, cpu, stride=stride)
    return {n: src[n] for n in ALLNUM}

report("REAL bank$0E $9400 s8", map_from(0x0E, 0x9400), null_draws=30)
report("bank$0D $B400 s8", map_from(0x0D, 0xB400))
report("bank$0F $8100 s8", map_from(0x0F, 0x8100))
report("bank$18 $8010 s16 (CL-217)", map_from(0x18, 0x8010, stride=16))
report("bank$18 $8010 s8", map_from(0x18, 0x8010))
report("bank$1E $B800 s8", map_from(0x1E, 0xB800))
