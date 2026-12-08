#!/usr/bin/env python3
"""CL-221: hard scene discriminator for the world-map probe.

CL-221 proved that the world_probe PH3 step "inside the city -> world map"
actually stayed in the PALACE: it triggers on any NT signature change, and the
palace has more than one screen. The capture tagged "world" therefore matched
xuzhou_palace at 0.6467, not any world map.

Hard discriminator found in the data (tile-number domains do NOT overlap):
  palace interior NT : tile numbers 0x80..0xDC (walls 0x80/0x90, floor 0x87, ...)
  static world grid  : CHR numbers 0x00..0x6E (95 distinct, from the ROM grid)
  static city grid   : CHR numbers 0x00..0x46 (4 distinct in xuzhou.json)

So a captured frame belongs to the world map iff its NT0 tile numbers fall
inside 0x00..0x6E and it is NOT explainable by the palace domain.

This module provides the gate so the probe (and any future capture run) can
tell "we reached the world map" from "we changed palace screen".
"""

WORLD_TILE_MIN = 0x00
WORLD_TILE_MAX = 0x6E
PALACE_TILE_MIN = 0x80
PALACE_TILE_MAX = 0xDC


def tile_domain(rows):
    vals = [v for row in rows for v in row]
    if not vals:
        return (0, 0, 0, set())
    return (min(vals), max(vals), len(set(vals)), set(vals))


def classify(rows, world_max=WORLD_TILE_MAX):
    """Return (scene, detail) for a captured NT (list of rows of tile numbers).

    scene is one of:
      "world"      - every tile number <= world_max (inside the world CHR domain)
      "palace"     - every tile number >= PALACE_TILE_MIN
      "mixed"      - spans both domains => stitched / wrong scene
      "other"      - neither domain
    """
    lo, hi, distinct, vals = tile_domain(rows)
    in_world = all(v <= world_max for v in vals)
    in_palace = all(v >= PALACE_TILE_MIN for v in vals)
    detail = "min=%02X max=%02X distinct=%d n=%d" % (lo, hi, distinct, sum(len(r) for r in rows))
    if in_world and not in_palace:
        return "world", detail
    if in_palace and not in_world:
        return "palace", detail
    if in_world and in_palace:
        return "mixed", detail
    return "other", detail


def looks_like_world(rows, world_max=WORLD_TILE_MAX, require_ratio=0.98, min_distinct=8):
    """Strict gate for a genuine world-map frame.

    Conditions (all required):
      * at least `min_distinct` distinct tile numbers (a blank / transition
        screen is all $00 and must NOT pass),
      * at least `require_ratio` of tile numbers inside the world CHR domain,
      * no tile number in the palace-only band 0x80..0xDC.
    """
    vals = [v for row in rows for v in row]
    if not vals:
        return False
    if len(set(vals)) < min_distinct:
        return False
    ok = sum(1 for v in vals if v <= world_max)
    ratio = ok / len(vals)
    return ratio >= require_ratio and not any(PALACE_TILE_MIN <= v <= PALACE_TILE_MAX for v in vals)


if __name__ == "__main__":
    import re
    import sys
    from pathlib import Path

    root = Path(sys.argv[1] if len(sys.argv) > 1 else ".")
    for meta in sorted(root.rglob("*_meta.txt")):
        stem = meta.name[:-9]
        nt = meta.with_name(stem + "_nt0.csv")
        if not nt.exists():
            continue
        rows = []
        for line in nt.read_text(encoding="utf-8", errors="replace").splitlines():
            vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
            if vals:
                rows.append(vals)
        if not rows:
            continue
        scene, detail = classify(rows)
        gate = "GATE-PASS" if looks_like_world(rows) else "gate-fail"
        print("%-14s %-7s %-4s %s" % (stem, scene, gate, detail))
