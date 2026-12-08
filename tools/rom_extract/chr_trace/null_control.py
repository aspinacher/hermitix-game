#!/usr/bin/env python3
"""CL-220 null control: is the 0.88/0.90 seam rate really evidence?

Randomly permutes the mapping tile-number -> source tile 100 times and
reports the null distribution of the same metric. If the real source is far
above the null, the seam agreement is evidence, not a 1bpp artefact.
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
USED = sorted({n for d in range(0, NCOL, 4) for f in range(0, NROW, 2)
                for uc in range(8) for ur in range(8) for n in world.unit_quads(d, f, uc, ur)})

def source_tiles(bank=0x0E, cpu=0x9400, count=0x100, stride=8):
    src = bank * 0x2000 + (cpu - 0x8000)
    out = []
    for k in range(count):
        out.append(bytes(prg[src + k * stride: src + k * stride + 8]) + b"\x00" * 8)
    return out

SRC = source_tiles()

def col(t, c):
    p0, p1 = t[:8], t[8:16]
    bit = 7 - c
    return [((p0[y] >> bit) & 1) | (((p1[y] >> bit) & 1) << 1) for y in range(8)]

def rates(mapping):
    res = {}
    for axis, (hs, vs) in SEAMS.items():
        hk = [(a, b) for a, b in hs if any(mapping[a]) and any(mapping[b])]
        vk = [(a, b) for a, b in vs if any(mapping[a]) and any(mapping[b])]
        hp = sum(sum(1 for x, y in zip(col(mapping[a], 7), col(mapping[b], 0)) if x == y) for a, b in hk) / max(8 * len(hk), 1)
        vp = sum(sum(1 for x, y in zip(col(mapping[a], 0), col(mapping[b], 7)) if x == y) for a, b in vk) / max(8 * len(vk), 1)
        res[axis] = (hp, vp)
    return res

ALLNUM = sorted({n for d in range(NCOL) for f in range(NROW) for uc in range(8) for ur in range(8) for n in world.unit_quads(d, f, uc, ur)})
real = {n: SRC[n] for n in ALLNUM}
r = rates(real)
print("REAL   rom h=%.4f v=%.4f | hx h=%.4f v=%.4f" % (r["rom"][0], r["rom"][1], r["hx-first"][0], r["hx-first"][1]))
rnd = random.Random(20261209)
nulls = []
for i in range(30):
    pool = [SRC[k] for k in rnd.sample(range(0x100), len(ALLNUM))]
    mapping = dict(zip(ALLNUM, pool))
    rr = rates(mapping)
    nulls.append(max((rr[a][0] + rr[a][1]) / 2 for a in rr))
nulls.sort()
print("NULL   n=30 best-axis mean: min=%.4f p50=%.4f p90=%.4f max=%.4f" % (nulls[0], nulls[len(nulls)//2], nulls[int(len(nulls)*0.9)], nulls[-1]))
