#!/usr/bin/env python3
"""CL-222: render candidate world-map CHR pages and the resulting world map.

CL-222 facts:
  * the tile table gives each 16x16 metatile as four CHR-RAM tile indices in
    the order TL,BL,TR,BR (byte-level proof in the CL-222 doc);
  * the used indices are 217 of 0..218 - a contiguous 256-tile CHR page;
  * the world-map scene chain uploads two pages: $DF93 (mode 1 = 1bpp, 128
    tiles -> PT1 $1000-$17FF) and $DFA6 (mode 0 = 2bpp, 128 tiles -> $1800-$1FFF).

This script renders, for a given pairing hypothesis:
  * the CHR page itself as a contact sheet (so Codex can judge whether the tiles
    look like terrain art), and
  * the full 128x32 world map assembled from the metatiles.

Pairing hypotheses:
  df93+dfa6   index 0..127 -> $DF93 page (1bpp), 128..255 -> $DFA6 page (2bpp)
  dfa6only    index i -> $DFA6 page tile i (2bpp only)
  df93only    index i -> $DF93 page tile i (1bpp only, clamped)

$DFA6 source depends on the runtime $49 (undecidable statically), so the
default sweep tries the documented bank/cpu candidates.
"""
import csv
import importlib.util
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
TT = ROOT / "research" / "tunshi-fc" / "数据表" / "maps" / "tile-table.csv"
OUT = ROOT / ".tmp" / "world-chr"
OUT.mkdir(parents=True, exist_ok=True)

spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)

raw = ROM.read_bytes()
PRG = raw[0x10:]

NES_PAL = [
    (84, 84, 84), (0, 30, 116), (8, 16, 144), (48, 0, 136), (68, 0, 100), (92, 0, 48), (84, 4, 0), (60, 24, 0),
    (32, 42, 0), (8, 58, 0), (0, 64, 0), (0, 60, 0), (0, 50, 60), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (152, 150, 152), (8, 76, 196), (48, 50, 236), (92, 30, 228), (136, 20, 176), (160, 20, 100), (152, 34, 32), (120, 60, 0),
    (84, 90, 0), (40, 114, 0), (8, 124, 0), (0, 118, 40), (0, 102, 120), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (76, 154, 236), (120, 124, 236), (176, 98, 236), (228, 84, 236), (236, 88, 180), (236, 106, 100), (212, 136, 32),
    (160, 170, 0), (116, 196, 0), (76, 208, 32), (56, 204, 108), (56, 180, 204), (60, 60, 60), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (168, 204, 236), (188, 188, 236), (212, 178, 236), (236, 174, 236), (236, 174, 212), (236, 180, 176), (228, 196, 144),
    (204, 210, 120), (180, 222, 120), (168, 226, 144), (152, 226, 180), (160, 162, 160), (0, 0, 0), (0, 0, 0),
]


def tile_pixels(data, pal):
    rows = []
    for r in range(8):
        lo = data[r] if r < len(data) else 0
        hi = data[r + 8] if r + 8 < len(data) else 0
        line = []
        for c in range(8):
            bit = 7 - c
            pi = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
            line.append(pal[pi] if pi < len(pal) else (0, 0, 0))
        rows.append(line)
    return rows


def df93_page():
    out = []
    base = 0x0E * 0x2000 + (0x9400 - 0x8000)
    for i in range(128):
        p = base + i * 8
        out.append(PRG[p:p + 8] + b"\x00" * 8)
    return out


def df93_page_shift1():
    out = []
    base = 0x0E * 0x2000 + (0x9400 - 0x8000)
    for i in range(128):
        p = base + i * 8
        d = PRG[p:p + 8]
        out.append((d[1:] if len(d) > 1 else b"") + b"\x00" * 8)
    return out


def dfa6_page(bank, cpu, stride=16, count=128):
    out = []
    base = bank * 0x2000 + (cpu - 0x8000)
    for i in range(count):
        p = base + i * stride
        out.append(PRG[p:p + 16])
    return out


def load_table():
    rows = list(csv.DictReader(open(TT, encoding="utf-8-sig")))
    tab = {}
    for r in rows:
        tab[(int(r["group_1D"]), int(r["tile_index"]))] = (
            int(r["quad_TL"]), int(r["quad_BL"]), int(r["quad_TR"]), int(r["quad_BR"]))
    return tab


TAB = load_table()
WORLD = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

PAL_GROUPS = {
    0: [NES_PAL[0x0D], NES_PAL[0x01], NES_PAL[0x0A], NES_PAL[0x02]],
    7: [NES_PAL[0x0D], NES_PAL[0x21], NES_PAL[0x16], NES_PAL[0x03]],
}


def render_page_sheet(tiles, pal, path, cols=16):
    rows = (len(tiles) + cols - 1) // cols
    img = Image.new("RGB", (cols * 8, rows * 8), (0, 0, 0))
    px = img.load()
    for i, data in enumerate(tiles):
        t = tile_pixels(data, pal)
        ox = (i % cols) * 8
        oy = (i // cols) * 8
        for r in range(8):
            for c in range(8):
                px[ox + c, oy + r] = t[r][c]
    img = img.resize((img.width * 4, img.height * 4), Image.NEAREST)
    img.save(path)
    return path


def render_world(page_for_index, path, scale=2):
    W = NCOL * 16
    H = NROW * 16
    # each world cell is 16 metatiles of 16px => cell = 256 px; 128 cells = 32768 px
    W = NCOL * 16 * 16
    H = NROW * 16 * 16
    img = Image.new("RGB", (W, H), (0, 0, 0))
    px = img.load()
    for d in range(NCOL):
        group = 0 if d < 80 else 7
        pal = PAL_GROUPS.get(group, PAL_GROUPS[0])
        for f in range(NROW):
            for uc in range(8):
                for ur in range(8):
                    rec = WORLD.unit_quads(d, f, uc, ur)
                    for sub_y in range(2):
                        for sub_x in range(2):
                            idx = rec[2 * sub_y + sub_x]
                            data = page_for_index(idx)
                            t = tile_pixels(data, pal)
                            ox = d * 16 + uc * 2 + sub_x
                            oy = f * 16 + ur * 2 + sub_y
                            for r in range(8):
                                for c in range(8):
                                    px[ox * 8 + c, oy * 8 + r] = t[r][c]
    img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(path)
    return path


P93 = df93_page()
P93s = df93_page_shift1()

print("rendering page sheets...")
render_page_sheet(P93, PAL_GROUPS[0], OUT / "page-df93.png")
render_page_sheet(P93s, PAL_GROUPS[0], OUT / "page-df93-shift1.png")
DFA6_CANDS = ((0x18, 0x8010, "b18-8010"), (0x15, 0x8AE0, "b15-8AE0"), (0x1E, 0xB800, "b1E-B800"))
for bank, cpu, tag in DFA6_CANDS:
    p = dfa6_page(bank, cpu)
    render_page_sheet(p, PAL_GROUPS[0], OUT / ("page-dfa6-%s.png" % tag))
print("  -> %s" % OUT)
print()

hyps = {
    "df93only": lambda i: P93[i] if i < 128 else b"\x00" * 16,
    "df93shift": lambda i: P93s[i] if i < 128 else b"\x00" * 16,
}
for bank, cpu, tag in DFA6_CANDS:
    second = dfa6_page(bank, cpu)

    def mk(first, second=second):
        def f(i):
            if i < 128:
                return first[i]
            j = i - 128
            return second[j] if j < len(second) else b"\x00" * 16
        return f
    hyps["dfa6only-" + tag] = (lambda s=second: (lambda i: s[i] if i < len(s) else b"\x00" * 16))()
    hyps["df93+dfa6-" + tag] = mk(P93)
    hyps["df93shift+dfa6-" + tag] = mk(P93s)

for name, fn in hyps.items():
    p = render_world(fn, OUT / ("world-%s.png" % name))
    print("  %-26s -> %s" % (name, p.name))
