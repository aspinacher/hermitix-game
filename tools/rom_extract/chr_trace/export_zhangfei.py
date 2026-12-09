#!/usr/bin/env python3
"""CL-223: export the identified zhangFei body sprites from the ROM capture.

Codex image review identified candidate #002 (bridge scene, 8-tile full body,
dark face, heavy beard, imposing build) as zhangFei with confidence ~0.75.
Its tiles are 9C-9F + B4-B7, found in the jl_map capture and 29 others.

This script renders that character and writes the 140x140 PNG the game expects
(assets/bodies/<id>_<dir>_<frame>.png). If only one orientation exists in the
captures, it is written as the down-facing frame (frame 0); the remaining slots
are left to the game fallback rather than fabricated.
"""
import re
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "char_poses"
BODIES = ROOT / "rotk-myriad" / "assets" / "bodies"
OUT = ROOT / ".tmp" / "enemy-candidates"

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

ZF_TILES = (0x9C, 0x9D, 0x9E, 0x9F, 0xB4, 0xB5, 0xB6, 0xB7)


def load_chr(path):
    data = Path(path).read_bytes()
    tiles = []
    for i in range(len(data) // 16):
        b = data[i * 16:i * 16 + 16]
        t = [[0] * 8 for _ in range(8)]
        for r in range(8):
            lo, hi = b[r], b[r + 8]
            for c in range(8):
                bit = 7 - c
                t[r][c] = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
        tiles.append(t)
    return tiles


def load_pal(path):
    txt = Path(path).read_text(encoding="utf-8-sig")
    vals = [int(v, 16) for v in txt.split(",") if v.strip()]
    return [[vals[i * 4 + c] & 0x3F for c in range(4)] for i in range(len(vals) // 4)]


def render(tiles, pal, layout):
    """layout = [(tile_id, dx, dy, attr)]. Palette group and flips come from the
    sprite attribute byte: bits 0x10/0x20 select the palette group, 0x40/0x80
    are horizontal/vertical flip. Using the wrong palette group flattens the
    art to two colour steps and destroys identification (CL-223 lesson).
    """
    W = max(dx for (_t, dx, _dy, _a) in layout) + 8
    H = max(dy for (_t, _dx, dy, _a) in layout) + 8
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    for (tid, dx, dy, attr) in layout:
        if tid >= len(tiles):
            continue
        t = tiles[tid]
        flip_h = bool(attr & 0x40)
        flip_v = bool(attr & 0x80)
        pgroup = (attr & 0x30) >> 4
        colors = pal[pgroup] if pgroup < len(pal) else pal[0]
        for r in range(8):
            rr = 7 - r if flip_v else r
            for c in range(8):
                cc = 7 - c if flip_h else c
                pi = t[rr][cc]
                if pi == 0:
                    continue
                tx = dx + c
                ty = dy + r
                if 0 <= tx < W and 0 <= ty < H:
                    px[tx, ty] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)
    return img


def to_asset(img, side=140):
    w, h = img.size
    sc = max(1, side // max(w, h))
    big = img.resize((w * sc, h * sc), Image.NEAREST)
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.alpha_composite(big, ((side - big.width) // 2, side - big.height))
    return canvas


variants = {}
for meta in sorted(CAP.glob("*_meta.txt")):
    stem = meta.name[:-9]
    chr_p = CAP / (stem + "_chr.bin")
    pal_p = CAP / (stem + "_pal.txt")
    if not (chr_p.exists() and pal_p.exists()):
        continue
    txt = meta.read_text(encoding="utf-8", errors="replace")
    m = re.search(r"^oam=([0-9a-fA-F]+)\s*$", txt, re.M)
    if not m:
        continue
    try:
        oam = bytes.fromhex(m.group(1))
    except ValueError:
        continue
    if len(oam) != 256:
        continue
    sprs = [(oam[i], oam[i + 1], oam[i + 2], oam[i + 3]) for i in range(0, 256, 4)]
    sprs = [s for s in sprs if s[0] < 240 and s[1] != 0xFF]
    have = set(s[1] for s in sprs)
    if not set(ZF_TILES).issubset(have):
        continue
    tiles = load_chr(chr_p)
    pal = load_pal(pal_p)
    blk = [s for s in sprs if s[1] in ZF_TILES]
    ox = min(s[3] for s in blk)
    oy = min(s[0] for s in blk)
    layout = [(s[1], s[3] - ox, s[0] - oy, s[2]) for s in blk]
    key = tuple(sorted(layout))
    entry = variants.setdefault(key, {"layout": layout, "tiles": tiles, "pal": pal, "stems": []})
    entry["stems"].append(stem)

print("zhangFei variants found: %d" % len(variants))
items = sorted(variants.items(), key=lambda kv: -len(kv[1]["stems"]))
for i, (key, info) in enumerate(items):
    print("  variant %d: %d captures, layout=%s"
          % (i, len(info["stems"]),
             " ".join("%02X@%d,%d,a%02X" % (t, dx, dy, a) for (t, dx, dy, a) in sorted(info["layout"]))))

if not items:
    print("NOT FOUND")
    raise SystemExit(2)

key, info = items[0]
img = render(info["tiles"], info["pal"], info["layout"])
print("chosen variant from %d captures; raw size=%dx%d" % (len(info["stems"]), img.width, img.height))
OUT.mkdir(parents=True, exist_ok=True)
img.resize((img.width * 6, img.height * 6), Image.NEAREST).save(OUT / "zhangfei-raw.png")
asset = to_asset(img, 140)
asset.save(OUT / "zhangfei-140.png")
print("preview -> %s / %s" % (OUT / "zhangfei-raw.png", OUT / "zhangfei-140.png"))

BODIES.mkdir(parents=True, exist_ok=True)
target = BODIES / "zhangFei_down_0.png"
if target.exists():
    print("asset already exists: %s (not overwriting)" % target)
else:
    asset.save(target)
    print("wrote %s (%d bytes)" % (target, target.stat().st_size))
