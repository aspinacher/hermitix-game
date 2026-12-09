#!/usr/bin/env python3
"""CL-223: map known characters to their tile sets, then find unknowns.

Ground truth already in the repo (.workbuddy/tools/extract_chars.py CHAR_SPECS,
verified by palace OAM comparisons):
  liuBei  = 1C-1F (pal0)
  xianDi  = 5C-5F (pal0, H-flip)
  caoCao  = 74-77 (pal2)
  zhuLing = 9C-9F (pal0)
  luZhao  = B4-B7 (pal1)
  guanYu  = 2C-2F (pal1)

So the bridge-scene candidates #001 (1C-1F + 5C-5F) and #002 (9C-9F + B4-B7)
are ALREADY KNOWN characters (liuBei+xianDi and zhuLing+luZhao), NOT zhangFei.
This script:
  1) builds the known character -> tile set table;
  2) scans every capture, splits sprites into individual characters, and labels
     each candidate as KNOWN(<name>) or UNKNOWN;
  3) lists the UNKNOWN candidates with their tile sets and capture coverage —
     those are the only ones that can be new characters (zhangFei, the enemies);
  4) renders a contact sheet of only the UNKNOWN candidates for Codex to judge.
"""
import re
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".tmp" / "enemy-candidates"
OUT.mkdir(parents=True, exist_ok=True)

KNOWN = {
    "liuBei": (0x1C, 0x1D, 0x1E, 0x1F),
    "xianDi": (0x5C, 0x5D, 0x5E, 0x5F),
    "caoCao": (0x74, 0x75, 0x76, 0x77),
    "zhuLing": (0x9C, 0x9D, 0x9E, 0x9F),
    "luZhao": (0xB4, 0xB5, 0xB6, 0xB7),
    "guanYu": (0x2C, 0x2D, 0x2E, 0x2F),
}
TILE2NAME = {}
for nm, ts in KNOWN.items():
    for t in ts:
        TILE2NAME.setdefault(t, nm)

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


def split_characters(sprs):
    by_pos = {}
    for s in sprs:
        by_pos[(s[3], s[0])] = s
    used = set()
    chars = []
    for s in sorted(sprs, key=lambda v: (v[3], v[0])):
        if (s[3], s[0]) in used:
            continue
        x, y = s[3], s[0]
        block = []
        for dy in (0, 8, 16, 24):
            row = []
            for dx in (0, 8):
                p = (x + dx, y + dy)
                if p in by_pos and p not in used:
                    row.append(by_pos[p])
            if len(row) == 2:
                block.extend(row)
            elif row:
                if not block:
                    block.extend(row)
                break
            if len(block) == 8:
                break
            if len(block) == 4:
                nxt = []
                for dy in (16, 24):
                    r2 = []
                    for dx in (0, 8):
                        p = (x + dx, y + dy)
                        if p in by_pos and p not in used:
                            r2.append(by_pos[p])
                    nxt.append(r2)
                if all(len(r2) == 2 for r2 in nxt):
                    block.extend(nxt[0] + nxt[1])
                break
        if len(block) < 2:
            continue
        for b in block:
            used.add((b[3], b[0]))
        chars.append(block)
    return chars


def render(tiles, pal, sprs, scale=6):
    ox = min(s[3] for s in sprs)
    oy = min(s[0] for s in sprs)
    W = max(s[3] for s in sprs) - ox + 8
    H = max(s[0] for s in sprs) - oy + 8
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    for (sy, tile, attr, sx) in sprs:
        if tile >= len(tiles):
            continue
        t = tiles[tile]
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
                tx = sx - ox + c
                ty = sy - oy + r
                if 0 <= tx < W and 0 <= ty < H:
                    px[tx, ty] = NES_PAL[colors[pi]] if pi < len(colors) else (0, 0, 0)
    return img.resize((img.width * scale, img.height * scale), Image.NEAREST)


CAPS = [
    ROOT / ".workbuddy" / "tools" / "out" / "char_poses",
    ROOT / ".workbuddy" / "tools" / "out" / "world_probe",
    ROOT / ".workbuddy" / "tools" / "out" / "batch_final",
]

found = {}
for capdir in CAPS:
    if not capdir.is_dir():
        continue
    for meta in sorted(capdir.glob("*_meta.txt")):
        stem = meta.name[:-9]
        chr_p = capdir / (stem + "_chr.bin")
        pal_p = capdir / (stem + "__pal.txt")
        if not pal_p.exists():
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
        sprs = [(oam[i], oam[i + 1], oam[i + 2], oam[i + 3]) for i in range(0, 256, 4)]
        sprs = [s for s in sprs if s[0] < 240 and s[1] != 0xFF]
        if not sprs:
            continue
        tiles = load_chr(chr_p)
        pal = load_pal(pal_p)
        for block in split_characters(sprs):
            if len(block) < 4:
                continue
            sig = (tuple(sorted(s[1] for s in block)), block[0][2] & 0x30)
            entry = found.setdefault(sig, {"block": block, "tiles": tiles, "pal": pal, "stem": stem, "stems": []})
            entry["stems"].append(stem)

known = []
unknown = []
for sig, info in found.items():
    names = sorted(set(TILE2NAME[t] for t in sig[0] if t in TILE2NAME))
    if len(names) >= len(sig[0]) // 2 and names:
        known.append((sig, info, names))
    else:
        unknown.append((sig, info, names))

print("total candidates: %d | KNOWN: %d | UNKNOWN: %d" % (len(found), len(known), len(unknown)))
print()
print("=== KNOWN (already extracted) ===")
for sig, info, names in sorted(known, key=lambda kv: -len(kv[1]["stems"])):
    print("  %-18s tiles=%s  captures=%d" % ("/".join(names),
          " ".join("%02X" % t for t in sig[0]), len(info["stems"])))
print()
print("=== UNKNOWN (candidate new characters) ===")
items = sorted(unknown, key=lambda kv: -len(kv[1]["stems"]))
for i, (sig, info, names) in enumerate(items):
    print("  %02d tiles=%-26s captures=%-4d stem=%s%s"
          % (i, " ".join("%02X" % t for t in sig[0]), len(info["stems"]), info["stem"],
             ("  (partial known: %s)" % "/".join(names)) if names else ""))

if items:
    COLS = 8
    SC = 5
    PAD = 8
    cellw = 16 * SC + PAD
    cellh = 32 * SC + PAD + 14
    rows = (len(items) + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * cellw, rows * cellh), (24, 24, 32))
    for i, (sig, info, names) in enumerate(items):
        img = render(info["tiles"], info["pal"], info["block"], scale=SC)
        sheet.paste(img, ((i % COLS) * cellw + PAD // 2, (i // COLS) * cellh + PAD // 2))
    sheet.save(OUT / "unknown-characters-sheet.png")
    print()
    print("UNKNOWN contact sheet -> %s (%dx%d)" % (OUT / "unknown-characters-sheet.png", sheet.width, sheet.height))
    with (OUT / "unknown-characters-index.txt").open("w", encoding="utf-8") as fo:
        for i, (sig, info, names) in enumerate(items):
            fo.write("%02d tiles=%s captures=%d stem=%s\n"
                     % (i, " ".join("%02X" % t for t in sig[0]), len(info["stems"]), info["stem"]))
