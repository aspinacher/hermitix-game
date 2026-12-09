#!/usr/bin/env python3
"""CL-223: enumerate candidate enemy/NPC sprites from runtime captures.

Priority (goal: 第一章优先): the 17 missing bodies are exactly chapter 1 and 2
characters - zhangFei (the bridge NPC in world1) plus every chapter-1 enemy
(jiLing, yuanYin, lvFeng, chenLan, leJiu, leiBo, zhangXun, yuanShu, cheZhou,
shanZei, touMu, huangJinZei, shuiZei) and dongZhuo/lvBu/chenDeng.

This script scans every capture that has an OAM dump, groups the sprites into
character-sized blocks (2x2 = 16x16 portrait, 2x4 = 16x32 standing), and writes
one contact sheet per distinct candidate so Codex can identify them visually.

Identification is by IMAGE (the rule: the lead never views images; Codex judges).
The candidate key is (x, y, tile indices) so the same character seen in several
captures collapses to one sheet.
"""
import importlib.util
import re
from collections import Counter, defaultdict
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".tmp" / "enemy-candidates"
OUT.mkdir(parents=True, exist_ok=True)

spec = importlib.util.spec_from_file_location("sx", ROOT / "tools" / "rom_extract" / "sprite_extract.py")
sx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sx)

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


def render_char(tiles, pal, sprs, scale=6):
    """sprs = list of (y, tile, attr, x) belonging to one character block.

    Sprite x/y in OAM are ABSOLUTE screen coordinates, so the block origin
    (min x, min y) must be subtracted before drawing, otherwise the pixels land
    far outside the 16x16 / 16x32 canvas.
    """
    ox = min(s[3] for s in sprs)
    oy = min(s[0] for s in sprs)
    maxdx = max(s[3] for s in sprs) - ox + 8
    maxdy = max(s[0] for s in sprs) - oy + 8
    W = max(16, maxdx)
    H = max(16, maxdy)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 255))
    px = img.load()
    for (sy, tile, attr, sx) in sprs:
        if tile >= len(tiles):
            continue
        flip_h = bool(attr & 0x40)
        flip_v = bool(attr & 0x80)
        t = tiles[tile]
        dx = sx - ox
        dy = sy - oy
        for r in range(8):
            rr = 7 - r if flip_v else r
            for c in range(8):
                cc = 7 - c if flip_h else c
                pi = t[rr][cc]
                # sprite palette: attr bits 0x10/0x20 select the palette group
                pbase = (attr & 0x30) >> 4
                colors = pal[pbase] if pbase < len(pal) else pal[0]
                tx = dx + cc
                ty = dy + r
                if 0 <= tx < W and 0 <= ty < H:
                    px[tx, ty] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)
    return img.resize((img.width * scale, img.height * scale), Image.NEAREST)


def groups_from_oam(oam):
    """Group sprites into character blocks: cluster by x/y proximity."""
    sprs = [(oam[i], oam[i + 1], oam[i + 2], oam[i + 3]) for i in range(0, 64 * 4, 4)]
    sprs = [(y, t, a, x) for (y, t, a, x) in sprs if y < 240 and t != 0xFF]
    out = []
    used = [False] * len(sprs)
    for i, s in enumerate(sprs):
        if used[i]:
            continue
        block = [s]
        used[i] = True
        changed = True
        while changed:
            changed = False
            for j, s2 in enumerate(sprs):
                if used[j]:
                    continue
                for b in block:
                    # same character: x within 24, y within 24
                    if abs(s2[3] - b[3]) <= 24 and abs(s2[0] - b[0]) <= 24:
                        block.append(s2)
                        used[j] = True
                        changed = True
                        break
        if len(block) >= 2:
            out.append(block)
    return out


CAPS = [
    ROOT / ".workbuddy" / "tools" / "out" / "char_poses",
    ROOT / ".workbuddy" / "tools" / "out" / "world_probe",
    ROOT / ".workbuddy" / "tools" / "out" / "batch_final",
]

seen = {}
for capdir in CAPS:
    if not capdir.is_dir():
        continue
    for meta in sorted(capdir.glob("*_meta.txt")):
        stem = meta.name[:-9]
        chr_p = capdir / (stem + "_chr.bin")
        pal_p = capdir / (stem + "_pal.txt")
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
        tiles = load_chr(chr_p)
        pal = load_pal(pal_p)
        for block in groups_from_oam(oam):
            # signature = sorted tile indices (identity independent of position)
            sig = tuple(sorted(t for (_y, t, _a, _x) in block))
            if sig in seen:
                seen[sig]["stems"].add(stem)
                continue
            seen[sig] = {"block": block, "stems": {stem}}

print("distinct character candidates: %d" % len(seen))
items = sorted(seen.items(), key=lambda kv: -len(kv[1]["block"]))

# contact sheet: 8 columns, each cell = one candidate at 4x
COLS = 8
SC = 4
PAD = 6
cellw = 16 * SC + PAD
cellh = 32 * SC + PAD + 12
rows = (len(items) + COLS - 1) // COLS
sheet = Image.new("RGB", (COLS * cellw, rows * cellh), (24, 24, 32))
spx = sheet.load()
for idx, (sig, info) in enumerate(items):
    cx = (idx % COLS) * cellw
    cy = (idx // COLS) * cellh
    img = render_char(tiles=None, pal=None, sprs=info["block"], scale=SC) if False else None
    # need tiles/pal for this candidate: store them on first sight
print()

# second pass: render (needs tiles/pal per candidate)
seen2 = {}
for capdir in CAPS:
    if not capdir.is_dir():
        continue
    for meta in sorted(capdir.glob("*_meta.txt")):
        stem = meta.name[:-9]
        chr_p = capdir / (stem + "_chr.bin")
        pal_p = capdir / (stem + "_pal.txt")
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
        tiles = load_chr(chr_p)
        pal = load_pal(pal_p)
        for block in groups_from_oam(oam):
            sig = tuple(sorted(t for (_y, t, _a, _x) in block))
            if sig in seen2:
                continue
            seen2[sig] = {"block": block, "tiles": tiles, "pal": pal, "stem": stem}

items = sorted(seen2.items(), key=lambda kv: (-len(kv[1]["block"]), kv[1]["stem"]))
sheet = Image.new("RGB", (COLS * cellw, rows * cellh), (24, 24, 32))
spx = sheet.load()
for idx, (sig, info) in enumerate(items):
    cx = (idx % COLS) * cellw
    cy = (idx // COLS) * cellh
    img = render_char(info["tiles"], info["pal"], info["block"], scale=SC)
    sheet.paste(img, (cx + PAD // 2, cy + PAD // 2))
sheet.save(OUT / "enemy-candidates-sheet.png")
print("contact sheet -> %s (%dx%d, %d candidates, 8 cols, each cell labelled by index order)"
      % (OUT / "enemy-candidates-sheet.png", sheet.width, sheet.height, len(items)))

with (OUT / "enemy-candidates-index.txt").open("w", encoding="utf-8") as fo:
    for idx, (sig, info) in enumerate(items):
        fo.write("%03d  sprites=%d  tiles=%s  stem=%s\n"
                 % (idx, len(info["block"]), " ".join("%02X" % t for t in sig), info["stem"]))
print("index -> %s" % (OUT / "enemy-candidates-index.txt"))
