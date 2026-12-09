#!/usr/bin/env python3
"""CL-224/W2: render a captured frame using TRUE PPU state (no guessing).

Usage: python render_capture_bg.py <capture_dir> <stem> <out.png> [scale]

Fixes over CL-223 (4 real defects):
  1. attribute table applied per 2x2 tile block (was ignored -> wrong colors)
  2. background pattern table from meta bg_pt (was guessed via ctrl&0x10; Mesen meta has no ctrl)
  3. sprite palettes from pal[16/20/24/28] (was 0/4/8/12 = BG palettes)
  4. scroll/nametable paging resolved from meta scroll/vram_v/nt_y_bit (was ignored)

Input dump format (tools/mesen_capture):
  nt0..nt3.csv (32x32), nt{0..3}_attr.txt (64B), chr.bin (8K), pal.txt (32B),
  oam.bin (256B), meta.txt (frame/scroll/vram_v/nt_y_bit/bg_pt/sprite_pt/large_sprites)
"""
import re
import sys
from pathlib import Path

from PIL import Image

# 2C02 palette (standard NES colors). Sprite entry 0 at index 16.
NES_PAL = [
    (84, 84, 84), (0, 30, 116), (8, 16, 144), (48, 0, 136), (68, 0, 100), (92, 0, 48), (84, 4, 0), (60, 24, 0),
    (32, 42, 0), (8, 58, 0), (0, 64, 0), (0, 60, 0), (0, 50, 60), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (152, 150, 152), (8, 76, 196), (48, 50, 236), (92, 30, 228), (136, 20, 176), (160, 20, 100), (152, 34, 32), (120, 60, 0),
    (84, 90, 0), (40, 114, 0), (8, 124, 0), (0, 118, 40), (0, 102, 120), (0, 0, 0), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (76, 154, 236), (120, 124, 236), (176, 98, 236), (228, 84, 236), (236, 88, 180), (236, 106, 100), (212, 136, 32),
    (160, 170, 0), (116, 196, 0), (76, 208, 32), (56, 204, 108), (56, 180, 204), (60, 60, 60), (0, 0, 0), (0, 0, 0),
    (236, 238, 236), (168, 204, 236), (188, 188, 236), (212, 178, 236), (236, 174, 236), (236, 174, 212), (236, 180, 176), (228, 196, 144),
    (204, 210, 120), (180, 222, 120), (168, 226, 144), (152, 226, 180), (160, 162, 160), (0, 0, 0), (0, 0, 0), (0, 0, 0),
]


def resolve(capdir, stem, suffix):
    # MesenCapture flat dump: <capdir>/<suffix>; legacy: <stem>_<suffix> / <stem>/<suffix>
    for candidate in (capdir / suffix, capdir / (stem + "_" + suffix), capdir / stem / suffix):
        if candidate.exists():
            return candidate
    raise FileNotFoundError(" / ".join(str(c) for c in (
        capdir / suffix, capdir / (stem + "_" + suffix), capdir / stem / suffix)))


def load_pal(path):
    vals = [int(v, 16) & 0x3F for v in path.read_text(encoding="utf-8-sig").split(",") if v.strip()]
    return vals[:32]


def load_nt(path):
    rows = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) & 0xFF for x in line.replace(",", " ").split() if x]
        if vals:
            rows.append(vals)
    return [r[:32] for r in rows[:32]]


def load_attr(path):
    vals = [int(v, 16) for v in path.read_text(encoding="utf-8-sig").split(",") if v.strip()]
    return vals[:64]


def tile_pixels(raw, addr, flip_h=False, flip_v=False):
    if addr + 16 > len(raw):
        return [[0] * 8 for _ in range(8)]
    d = raw[addr:addr + 16]
    out = []
    for r in range(8):
        rr = 7 - r if flip_v else r
        lo, hi = d[rr], d[rr + 8]
        line = []
        for c in range(8):
            cc = 7 - c if flip_h else c
            bit = 7 - cc
            line.append(((lo >> bit) & 1) | (((hi >> bit) & 1) << 1))
        out.append(line)
    return out


def attr_palette(attr, tx, ty, quad):
    """NES attribute byte: 4 palettes per byte, arranged in 2x2 tiles.

    bits 0-1 -> top-left, 2-3 -> top-right, 4-5 -> bottom-left, 6-7 -> bottom-right.
    quad: 0=TL, 1=TR, 2=BL, 3=BR (of the 2x2 block).
    """
    if not attr:
        return 0
    idx = (ty // 2) * 8 + (tx // 2)
    if idx >= len(attr):
        return 0
    shift = {0: 0, 1: 2, 2: 4, 3: 6}[quad]
    return (attr[idx] >> shift) & 0x03


def parse_meta(text):
    def num(key, default=0):
        m = re.search(r"\b" + re.escape(key) + r"=([0-9A-Fa-fx]+)", text)
        if not m:
            return default
        s = m.group(1)
        if s.lower().startswith("0x"):
            return int(s, 16)
        # Mesen meta uses bare hex for vram_v/ctrl (e.g. 0C02, 08)
        if re.fullmatch(r"[0-9A-Fa-f]*[A-Fa-f][0-9A-Fa-f]*", s):
            return int(s, 16)
        return int(s, 10)
    m = re.search(r"scroll=\((\d+),(\d+)\)", text)
    sx, sy = (int(m.group(1)), int(m.group(2))) if m else (0, 0)
    return {
        "scroll": (sx, sy),
        "bg_pt": num("bg_pt"),
        "sprite_pt": num("sprite_pt"),
        "large": num("large_sprites") == 1,
        "nt_y_bit": num("nt_y_bit"),
        "vram_v": num("vram_v"),
    }


def main():
    capdir = Path(sys.argv[1])
    stem = sys.argv[2]
    outp = Path(sys.argv[3])
    scale = int(sys.argv[4]) if len(sys.argv) > 4 else 3

    meta = parse_meta(resolve(capdir, stem, "meta.txt").read_text(encoding="utf-8", errors="replace"))
    bg_pt = meta["bg_pt"]                      # FIX 2: true pattern table, no ctrl guess
    sprite_pt = meta["sprite_pt"]
    raw = Path(resolve(capdir, stem, "chr.bin")).read_bytes()
    pal = load_pal(resolve(capdir, stem, "pal.txt"))

    # FIX 4: pick nametable page from scroll + mirroring. Vertical scroll crossing
    # 240 uses NT2/NT3 (mirror vertical) or NT0/NT1 (mirror horizontal).
    sx, sy = meta["scroll"]
    base = 2 if (sy >= 240 and meta["nt_y_bit"]) else 0
    mirror_v = "vertical" in resolve(capdir, stem, "meta.txt").read_text(encoding="utf-8", errors="replace").lower()
    if mirror_v and sy >= 240:
        base = 2
    page = base + (sx // 256) % 2
    page_available = (capdir / ("nt%d.csv" % page)).exists() or (capdir / stem / ("nt%d.csv" % page)).exists()
    if not page_available:
        # Legacy dumps (pre CL-224) only have nt0/nt1 -> degrade gracefully
        page = page % 2
    nt = load_nt(resolve(capdir, stem, "nt%d.csv" % page))
    # Legacy 30-row dumps: pad to 32 with empty tiles (CL-224 fixed to 32 rows)
    while len(nt) < 32:
        nt.append([0] * 32)
    attr_path = resolve(capdir, stem, "nt%d_attr.txt" % page)
    attr = load_attr(attr_path) if attr_path.exists() else []

    # Render full 32x32-tile page (256x256 px); caller crops to viewport if needed.
    W, H = 256, 256
    img = Image.new("RGB", (W, H), (0, 0, 0))
    px = img.load()
    for ty in range(32):
        for tx in range(32):
            num = nt[ty][tx]
            palette_idx = attr_palette(attr, tx, ty, (ty % 2) * 2 + (tx % 2))
            colors = pal[palette_idx * 4:palette_idx * 4 + 4]  # FIX 1: attr palette
            t = tile_pixels(raw, bg_pt + num * 16)
            for r in range(8):
                for c in range(8):
                    pi = t[r][c]
                    if pi == 0:
                        continue
                    y = ty * 8 + r
                    x = tx * 8 + c
                    if 0 <= x < W and 0 <= y < H:
                        px[x, y] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)

    # Composite sprites (FIX 3: sprite palette entries at 16/20/24/28)
    oam = Path(resolve(capdir, stem, "oam.bin")).read_bytes()[:256]
    for i in range(64):
        sy_o, tile, attr_o, sx_o = oam[i * 4:i * 4 + 4]
        if tile == 0xFF or sy_o >= 240:
            continue
        if meta["large"]:
            # 8x16 sprites: tile index bit0 selects PT bank, pair is tile&0xFE
            pt = (tile & 1) * 0x1000
            t0 = tile_pixels(raw, pt + (tile & 0xFE) * 16)
            t1 = tile_pixels(raw, pt + (tile & 0xFE) * 16 + 16)
            tiles = [t0, t1]
        else:
            tiles = [tile_pixels(raw, sprite_pt + tile * 16)]
        flip_h = bool(attr_o & 0x40)
        flip_v = bool(attr_o & 0x80)
        pgroup = (attr_o & 0x03)              # sprite palette 0..3
        colors = pal[16 + pgroup * 4:16 + pgroup * 4 + 4]
        for bank, t in enumerate(tiles):
            for r in range(8):
                rr = 7 - r if flip_v else r
                for c in range(8):
                    cc = 7 - c if flip_h else c
                    pi = t[rr][cc]
                    if pi == 0:
                        continue
                    tx = sx_o + c
                    ty = sy_o + r + bank * 8
                    if 0 <= tx < W and 0 <= ty < H:
                        px[tx, ty] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)

    img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(outp)
    print("%s -> %s (%dx%d) bg_pt=$%04X sprite_pt=$%04X page=%d scroll=(%d,%d)" % (
        stem, outp, img.width, img.height, bg_pt, sprite_pt, page, sx, sy))


if __name__ == "__main__":
    main()
