#!/usr/bin/env python3
"""CL-223: enumerate EVERY distinct visible tile set across all captures.

The palace walk (replica_story4/wk001..wk015) showed the visible tile set CHANGING
with scroll depth: 18-1B / 58-5B / 70-73 / 98-9B / B0-B3 at various rows, and
24-27 + CC-CF at the door event. These are NOT in CHAR_SPECS - they are palace
corridor characters and possibly the event NPC (guanYu at the door).

This script scans every *_meta.txt under .workbuddy/tools/out, extracts the
visible tile set per frame, and reports every distinct set with the captures
and scroll positions where it occurs - so the full sprite inventory of the
existing corpus is known before deciding what is still missing.
"""
import re
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
OUT = ROOT / ".workbuddy" / "tools" / "out"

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

sets = defaultdict(list)
for meta in sorted(OUT.rglob("*_meta.txt")):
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
    tiles = tuple(sorted(set(oam[i * 4 + 1] for i in range(64)
                           if oam[i * 4 + 1] != 0xFF and 0x08 < oam[i * 4] < 0xEF)))
    if not tiles:
        continue
    head = txt.splitlines()[0] if txt else ""
    scroll = ""
    ms = re.search(r"scroll=\((\d+),(\d+)\)", head)
    if ms:
        scroll = "scroll=(%s,%s)" % (ms.group(1), ms.group(2))
    sets[tiles].append((str(meta.relative_to(OUT)).replace("\\", "/"), scroll))

print("distinct visible tile sets: %d" % len(sets))
print()
alltiles = Counter()
for ts in sets:
    alltiles.update(ts)
print("every visible tile number seen anywhere: %d" % len(alltiles))
print("  %s" % " ".join("%02X" % t for t in sorted(alltiles)))
print("  of which KNOWN-character tiles: %s"
      % " ".join("%02X(%s)" % (t, TILE2NAME[t]) for t in sorted(alltiles) if t in TILE2NAME))
print()

unknown_tiles = sorted(t for t in alltiles if t not in TILE2NAME)
print("=== tile sets and their unknown tiles ===")
for ts, occ in sorted(sets.items(), key=lambda kv: -len(kv[1])):
    unk = [t for t in ts if t not in TILE2NAME]
    kn = [t for t in ts if t in TILE2NAME]
    print("  %-46s n=%-4d known=%-22s unknown=%s"
          % (" ".join("%02X" % t for t in ts), len(occ),
             "/".join(sorted(set(TILE2NAME[t] for t in kn))) or "-",
             " ".join("%02X" % t for t in unk) or "-"))
    print("      e.g. %s  %s" % (occ[0][0], occ[0][1]))
