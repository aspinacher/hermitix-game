#!/usr/bin/env python3
"""CL-223: render a captured frame (NT0 + sprites over it) for image judgment.

Usage: python render_capture_bg.py <capture_dir> <stem> <out.png> [scale]

Renders the captured CHR-RAM through the captured nametable using the capture
PPUCTRL background-pattern-table bit, then composites the OAM sprites on top.
This reproduces what the player actually saw, so Codex can judge the frame.
"""
import re
import sys
from pathlib import Path

from PIL import Image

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


def load_chr(path):
    return Path(path).read_bytes()


def load_pal(path):
    txt = Path(path).read_text(encoding="utf-8-sig")
    vals = [int(v, 16) for v in txt.split(",") if v.strip()]
    return [[vals[i * 4 + c] & 0x3F for c in range(4)] for i in range(len(vals) // 4)]


def tile_pixels(raw, off):
    if off + 16 > len(raw):
        return [[0] * 8 for _ in range(8)]
    d = raw[off:off + 16]
    out = []
    for r in range(8):
        lo, hi = d[r], d[r + 8]
        line = []
        for c in range(8):
            bit = 7 - c
            line.append(((lo >> bit) & 1) | (((hi >> bit) & 1) << 1))
        out.append(line)
    return out


def resolve(capdir, stem, suffix):
    """Mesen dumps use <stem>_<suffix>; nesemu captures use <stem>_<suffix> too,
    but Mesen per-frame dirs are <capdir>/<stem>/<suffix>. Try both."""
    a = capdir / (stem + "_" + suffix)
    if a.exists():
        return a
    b = capdir / stem / suffix
    if b.exists():
        return b
    raise FileNotFoundError(str(a) + " / " + str(b))


def main():
    capdir = Path(sys.argv[1])
    stem = sys.argv[2]
    outp = Path(sys.argv[3])
    scale = int(sys.argv[4]) if len(sys.argv) > 4 else 3

    meta = resolve(capdir, stem, "meta.txt").read_text(encoding="utf-8", errors="replace")
    mc = re.search(r"ctrl=([0-9A-Fa-f]+)", meta)
    ctrl = int(mc.group(1), 16) if mc else 0
    bg_pt = 0x1000 if (ctrl & 0x10) else 0x0000
    raw = load_chr(resolve(capdir, stem, "chr.bin"))
    pal = load_pal(resolve(capdir, stem, "pal.txt"))

    rows = []
    for line in resolve(capdir, stem, "nt0.csv").read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in line.replace(",", " ").split() if x]
        if vals:
            rows.append(vals)

    W = max(len(r) for r in rows) * 8
    H = len(rows) * 8
    img = Image.new("RGB", (W, H), (0, 0, 0))
    px = img.load()
    for y, row in enumerate(rows):
        for x, num in enumerate(row):
            t = tile_pixels(raw, bg_pt + num * 16)
            for r in range(8):
                for c in range(8):
                    pi = t[r][c]
                    if pi == 0:
                        continue
                    colors = pal[0] if pal else [0, 1, 2, 3]
                    px[x * 8 + c, y * 8 + r] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)

    # composite sprites
    mo = re.search(r"^oam=([0-9a-fA-F]+)\s*$", meta, re.M)
    if mo:
        oam = bytes.fromhex(mo.group(1))
        for i in range(64):
            sy, tile, attr, sx = oam[i * 4:i * 4 + 4]
            if tile == 0xFF or sy >= 240:
                continue
            t = tile_pixels(raw, 0x1000 + tile * 16)
            flip_h = bool(attr & 0x40)
            flip_v = bool(attr & 0x80)
            pgroup = (attr & 0x30) >> 4
            colors = pal[pgroup] if pgroup < len(pal) else (pal[0] if pal else [0, 1, 2, 3])
            for r in range(8):
                rr = 7 - r if flip_v else r
                for c in range(8):
                    cc = 7 - c if flip_h else c
                    pi = t[rr][cc]
                    if pi == 0:
                        continue
                    tx = sx + c
                    ty = sy + r
                    if 0 <= tx < W and 0 <= ty < H:
                        px[tx, ty] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)

    img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(outp)
    print("%s -> %s (%dx%d) ctrl=%02X bg_pt=$%04X" % (stem, outp, img.width, img.height, ctrl, bg_pt))


if __name__ == "__main__":
    main()
