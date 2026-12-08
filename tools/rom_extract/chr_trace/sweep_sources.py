#!/usr/bin/env python3
"""CL-220 focused CHR source sweep with corrected axis-sensitive metrics.

Precomputes the structural seams once (CHR-independent), then scores each
CHR-source candidate by pixel seam agreement on non-empty samples only,
plus anti-triviality guards (distinct contents / most-common ratio).
"""
import importlib.util
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
prg = ROM.read_bytes()[0x10:]
NCOL, NROW = wmr.NCOL, wmr.NROW

def bank_prg(bank, cpu):
    return bank * 0x2000 + (cpu - 0x8000)

base_world = wmr.World(str(ROM), axis="rom")

# ---- precompute structural seams per axis ----------------------------------
def quad_map(rec, axis):
    if axis == "rom":
        return {"tl": rec[0], "tr": rec[1], "bl": rec[2], "br": rec[3]}
    return {"tl": rec[0], "tr": rec[2], "bl": rec[1], "br": rec[3]}

def build_seams(axis):
    hs, vs = [], []
    for d in range(NCOL - 1):
        for f in range(NROW):
            for ur in range(8):
                a = quad_map(base_world.unit_quads(d, f, 7, ur), axis)
                b = quad_map(base_world.unit_quads(d + 1, f, 0, ur), axis)
                ta = a["tr"] if ur < 4 else a["br"]
                tb = b["tl"] if ur < 4 else b["bl"]
                hs.append((ta, tb))
    for d in range(NCOL):
        for f in range(NROW - 1):
            for uc in range(8):
                a = quad_map(base_world.unit_quads(d, f, uc, 7), axis)
                b = quad_map(base_world.unit_quads(d, f + 1, uc, 0), axis)
                ta = a["bl"] if uc < 4 else a["br"]
                tb = b["tl"] if uc < 4 else b["tr"]
                vs.append((ta, tb))
    return hs, vs

SEAMS = {a: build_seams(a) for a in ("rom", "hx-first")}

USED = set()
for d in range(0, NCOL, 4):
    for f in range(0, NROW, 2):
        for uc in range(8):
            for ur in range(8):
                USED.update(base_world.unit_quads(d, f, uc, ur))
USED = sorted(USED)
print("used CHR tile numbers: %d (0x%02X..0x%02X)" % (len(USED), USED[0], USED[-1]))

def make_tiles(bank, cpu, stride, map_off):
    """tile number n -> ROM bytes at bank/cpu + (n - map_off)*stride"""
    src = bank_prg(bank, cpu)
    tiles = {}
    for n in range(0, 0x100):
        off = src + (n - map_off) * stride
        if off < 0 or off + stride > len(prg):
            tiles[n] = b"\x00" * 16
            continue
        if stride == 16:
            tiles[n] = bytes(prg[off:off + 16])
        else:
            tiles[n] = bytes(prg[off:off + 8]) + b"\x00" * 8
    return tiles

def col_pixels(t, col):
    p0, p1 = t[:8], t[8:16]
    bit = 7 - col
    return [((p0[y] >> bit) & 1) | (((p1[y] >> bit) & 1) << 1) for y in range(8)]

def score(tiles):
    out = {}
    contents = {}
    for n in USED:
        contents[tiles[n]] = contents.get(tiles[n], 0) + 1
    most = max(contents.values()) / len(USED)
    for axis, (hs, vs) in SEAMS.items():
        hkeep = [(a, b) for (a, b) in hs if any(tiles[a]) and any(tiles[b])]
        vkeep = [(a, b) for (a, b) in vs if any(tiles[a]) and any(tiles[b])]
        hp = sum(sum(1 for x, y in zip(col_pixels(tiles[a], 7), col_pixels(tiles[b], 0)) if x == y) for a, b in hkeep)
        vp = sum(sum(1 for x, y in zip(col_pixels(tiles[a], 0), col_pixels(tiles[b], 7)) if x == y) for a, b in vkeep)
        hp /= max(8 * len(hkeep), 1)
        vp /= max(8 * len(vkeep), 1)
        hstruct = sum(1 for a, b in hkeep if a == b) / max(len(hkeep), 1)
        vstruct = sum(1 for a, b in vkeep if a == b) / max(len(vkeep), 1)
        out[axis] = (hp, vp, hstruct, vstruct, len(hkeep), len(vkeep))
    return out, len(contents), most

results = []
for bank in (0x0C, 0x0D, 0x0E, 0x0F, 0x10, 0x11, 0x12, 0x13, 0x18, 0x1E):
    for cpu in (0x8000, 0x8100, 0x9000, 0x9400, 0xA000, 0xB800, 0xB400, 0xB200):
        for stride, map_off in ((8, 0), (8, 0x10), (16, 0), (16, 0x10)):
            tiles = make_tiles(bank, cpu, stride, map_off)
            res, distinct, most = score(tiles)
            best = max((res[a][0] + res[a][1]) / 2 for a in res)
            results.append((best, bank, cpu, stride, map_off, distinct, most, res))
results.sort(reverse=True, key=lambda x: x[0])
print("\ntop candidates by mean best-axis pixel seam:")
for best, bank, cpu, stride, map_off, distinct, most, res in results[:15]:
    r = res["rom"]
    x = res["hx-first"]
    print("  bank=$%02X cpu=$%04X stride=%2d map_off=$%02X distinct=%2d most=%.3f | rom px h=%.4f v=%.4f | hx px h=%.4f v=%.4f"
          % (bank, cpu, stride, map_off, distinct, most, r[0], r[1], x[0], x[1]))
