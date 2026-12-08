#!/usr/bin/env python3
"""Scan EVERY capture meta under .workbuddy/tools/out for non-player characters.

Many probe scripts write the full OAM as hex into <stem>_meta.txt but never
write oam.bin. This scanner reads every such meta, reconstructs the OAM, and
lists non-player character sprite groups (x,y,count,size) together with the
capture stem, so each can be routed to sprite_extract.py --export-body.
"""
import importlib.util
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".workbuddy" / "tools" / "out"
spec = importlib.util.spec_from_file_location("sx", ROOT / "tools" / "rom_extract" / "sprite_extract.py")
sx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sx)


def oam_from_meta(path):
    try:
        txt = path.read_text(encoding="utf-8", errors="replace")
    except Exception:
        return None
    m = re.search(r"^oam=([0-9a-fA-F]+)\s*$", txt, re.M)
    if not m:
        return None
    h = m.group(1)
    if len(h) != 512:
        return None
    try:
        return bytes.fromhex(h)
    except ValueError:
        return None


def chars_of(oam):
    sprs = [(oam[i * 4], oam[i * 4 + 1], oam[i * 4 + 2], oam[i * 4 + 3]) for i in range(64)]
    sprs = sx.valid_sprs(sprs)
    return sx.find_chars(sprs)


metas = sorted(OUT.rglob("*_meta.txt")) + sorted(OUT.rglob("meta.txt"))
print("meta files scanned:", len(metas))
found = {}
for meta in metas:
    oam = oam_from_meta(meta)
    if oam is None:
        continue
    stem = meta.name[:-9] if meta.name.endswith("_meta.txt") else meta.stem
    for (cx, cy, sp) in chars_of(oam):
        w = (max(s[3] for s in sp) + 8 - min(s[3] for s in sp)) // 8
        h = (max(s[0] for s in sp) + 8 - min(s[0] for s in sp)) // 8
        is_player = cx in (128, 136) and 95 <= cy <= 120
        if is_player:
            continue
        key = (cx, cy, len(sp), w, h)
        found.setdefault(key, set()).add(stem)

print("distinct non-player character groups:", len(found))
for key in sorted(found):
    cx, cy, n, w, h = key
    stems = sorted(found[key])
    print("  x=%-4d y=%-4d sprites=%-2d size=%dx%d  stems=%s"
          % (cx, cy, n, w, h, ",".join(stems[:8])))
