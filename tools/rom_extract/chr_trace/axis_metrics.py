#!/usr/bin/env python3
"""CL-220: corrected axis-sensitive world-map CHR seam metrics.

Corrections vs world_map_render.py --selftest:
  1) the old selftest never consumed self.axis -> its h/v numbers were
     identical for --axis rom and --axis hx-first (verified in CL-220);
  2) seam sampling must pair the correct quadrant halves:
       horizontal seam: right half of left unit vs left half of right unit
       vertical   seam: bottom half of upper unit vs top half of lower unit
  3) candidates must be compared on a common sample basis and guarded
     against trivial solutions (content diversity + most-common ratio).

BG pattern table base is a hypothesis (0x0000 PT0 / 0x1000 PT1).
CHR source layout is a hypothesis (8B 1bpp + zero plane / 16B 2bpp).
"""
import importlib.util
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
prg = ROM.read_bytes()[0x10:]

def bank_prg(bank, cpu):
    return bank * 0x2000 + (cpu - 0x8000)

def build_tiles(bank, cpu, count, stride):
    """Return list of 16B tiles (CHR RAM layout) built from ROM bytes.
    stride=8  -> 1bpp: 8 source bytes as plane0, plane1 = 0
    stride=16 -> 2bpp: 16 source bytes
    """
    src = bank_prg(bank, cpu)
    out = []
    for n in range(count):
        if stride == 16:
            out.append(bytes(prg[src + n * 16: src + n * 16 + 16]))
        else:
            out.append(bytes(prg[src + n * 8: src + n * 8 + 8]) + b"\x00" * 8)
    return out

class Cand:
    def __init__(self, name, tiles, pt_base, note):
        self.name = name
        self.tiles = tiles
        self.pt_base = pt_base
        self.note = note

def make_candidates():
    c = []
    c.append(Cand("S0_bank18_PT0_s16", build_tiles(0x18, 0x8010, 128, 16), 0x0000, "CL-217 default"))
    c.append(Cand("S1_bank18_PT0_s8", build_tiles(0x18, 0x8010, 128, 8), 0x0000, "same bank, 1bpp stride"))
    c.append(Cand("S2_bank0E_PT0_s8", build_tiles(0x0E, 0x9400, 128, 8), 0x0000, "bank $0E $9400 -> PT0"))
    c.append(Cand("S3_bank0E_PT1_s8", build_tiles(0x0E, 0x9400, 128, 8), 0x1000, "bank $0E $9400 -> PT1"))
    c.append(Cand("S4_bank0E_PT1_s16", build_tiles(0x0E, 0x9400, 128, 16), 0x1000, "bank $0E $9400 2bpp -> PT1"))
    c.append(Cand("S5_bank0E_PT0_s16", build_tiles(0x0E, 0x9400, 128, 16), 0x0000, "bank $0E $9400 2bpp -> PT0"))
    c.append(Cand("S6_bank1E_PT1_s8", build_tiles(0x1E, 0xB800, 128, 8), 0x1000, "bank $1E $B800 -> PT1"))
    c.append(Cand("S7_bank18_PT1_s16", build_tiles(0x18, 0x8010, 128, 16), 0x1000, "CL-217 bytes but PT1"))
    return c

class World(wmr.World):
    def __init__(self, cand):
        super().__init__(str(ROM), axis="rom")
        self.cand = cand
    def chr_tile(self, n):
        idx = self.cand.pt_base // 16 + n
        if idx < 0 or idx >= len(self.cand.tiles):
            return b"\x00" * 16
        return self.cand.tiles[idx]

def quad_map(rec, axis):
    """return dict tl,tr,bl,br for the requested axis mapping."""
    if axis == "rom":
        # renderer: t = rec[2*hy+hx]  -> rec = [TL,TR,BL,BR]
        return {"tl": rec[0], "tr": rec[1], "bl": rec[2], "br": rec[3]}
    # renderer: t = rec[2*hx+hy]  -> rec = [TL,BL,TR,BR]
    return {"tl": rec[0], "tr": rec[2], "bl": rec[1], "br": rec[3]}

def tile_col(world, n, col):
    t = world.chr_tile(n)
    p0, p1 = t[:8], t[8:16]
    bit = 7 - col
    return [((p0[y] >> bit) & 1) | (((p1[y] >> bit) & 1) << 1) for y in range(8)]

def h_seams(world, axis):
    for d in range(wmr.NCOL - 1):
        for f in range(wmr.NROW):
            for ur in range(8):
                a = quad_map(world.unit_quads(d, f, 7, ur), axis)
                b = quad_map(world.unit_quads(d + 1, f, 0, ur), axis)
                # unit row: ur 0..3 -> top half, 4..7 -> bottom half
                ta = a["tr"] if ur < 4 else a["br"]
                tb = b["tl"] if ur < 4 else b["bl"]
                yield ta, tb, tile_col(world, ta, 7), tile_col(world, tb, 0)

def v_seams(world, axis):
    for d in range(wmr.NCOL):
        for f in range(wmr.NROW - 1):
            for uc in range(8):
                a = quad_map(world.unit_quads(d, f, uc, 7), axis)
                b = quad_map(world.unit_quads(d, f + 1, uc, 0), axis)
                ta = a["bl"] if uc < 4 else a["br"]
                tb = b["tl"] if uc < 4 else b["tr"]
                yield ta, tb, tile_col(world, ta, 0), tile_col(world, tb, 7)

def analyze(cand):
    world = World(cand)
    used = set()
    for d in range(0, wmr.NCOL, 4):
        for f in range(0, wmr.NROW, 2):
            for uc in range(8):
                for ur in range(8):
                    used.update(world.unit_quads(d, f, uc, ur))
    contents = {}
    for n in used:
        contents[world.chr_tile(n)] = contents.get(world.chr_tile(n), 0) + 1
    most = max(contents.values()) / max(len(used), 1)
    print("%s  [%s]  tiles=%d distinct=%d most_common=%.4f" % (cand.name, cand.note, len(used), len(contents), most))
    for axis in ("rom", "hx-first"):
        hk = [(a, b, pa, pb) for (a, b, pa, pb) in h_seams(world, axis)
              if any(world.chr_tile(a)) and any(world.chr_tile(b))]
        vk = [(a, b, pa, pb) for (a, b, pa, pb) in v_seams(world, axis)
              if any(world.chr_tile(a)) and any(world.chr_tile(b))]
        hs = sum(1 for (a, b, _, _) in hk if a == b) / max(len(hk), 1)
        vs = sum(1 for (a, b, _, _) in vk if a == b) / max(len(vk), 1)
        hp = sum(sum(1 for x, y in zip(pa, pb) if x == y) for (_, _, pa, pb) in hk) / max(8 * len(hk), 1)
        vp = sum(sum(1 for x, y in zip(pa, pb) if x == y) for (_, _, pa, pb) in vk) / max(8 * len(vk), 1)
        print("   axis=%-8s struct h=%.4f v=%.4f | pixel h=%.4f v=%.4f | n=%d/%d"
              % (axis, hs, vs, hp, vp, len(hk), len(vk)))

for cand in make_candidates():
    analyze(cand)
