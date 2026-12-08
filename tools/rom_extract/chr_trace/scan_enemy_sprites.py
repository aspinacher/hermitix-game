#!/usr/bin/env python3
"""Scan every world_probe capture for non-player character sprites (enemies).

The player sprite always sits around x=128/136 (16x16 2x2 sprite block) with
y around 107. Any other x-adjacent sprite group in the same frame is a scene
character (enemy / NPC). For each candidate we report its x, y, sprite count
and size so it can be routed into sprite_extract.py --export-body.
"""
import importlib.util
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
spec = importlib.util.spec_from_file_location("sx", ROOT / "tools" / "rom_extract" / "sprite_extract.py")
sx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sx)


def oam_of(tag):
    meta = CAP / (tag + "_meta.txt")
    if not meta.exists():
        return None
    for line in meta.read_text(encoding="utf-8", errors="replace").splitlines():
        if line.startswith("oam="):
            try:
                d = bytes.fromhex(line[4:].strip())
            except ValueError:
                return None
            return d if len(d) == 256 else None
    return None


tags = sorted(p.name.replace("_meta.txt", "") for p in CAP.glob("*_meta.txt"))
found = {}
for tag in tags:
    oam = oam_of(tag)
    if oam is None:
        continue
    sprs = sx.valid_sprs(sx.load_oam_bytes(oam) if hasattr(sx, "load_oam_bytes") else
                         [(oam[i * 4], oam[i * 4 + 1], oam[i * 4 + 2], oam[i * 4 + 3]) for i in range(64)])
    chars = sx.find_chars(sprs)
    for (cx, cy, sp) in chars:
        w = (max(s[3] for s in sp) + 8 - min(s[3] for s in sp)) // 8
        h = (max(s[0] for s in sp) + 8 - min(s[0] for s in sp)) // 8
        is_player = cx in (128, 136) and 95 <= cy <= 120
        if is_player:
            continue
        key = (cx, cy, len(sp), w, h)
        found.setdefault(key, []).append(tag)

print("non-player character candidates: %d distinct (x,y,n,w,h)" % len(found))
for key in sorted(found):
    cx, cy, n, w, h = key
    tags_here = found[key]
    print("  x=%-4d y=%-4d sprites=%-2d size=%dx%d  tags=%s" % (cx, cy, n, w, h, ",".join(sorted(set(tags_here))[:6])))
