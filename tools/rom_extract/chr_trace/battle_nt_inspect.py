#!/usr/bin/env python3
"""CL-223: inspect battle-scene NT0 AND NT1.

p0_f01200 and p5_b0 share the same NT hash and OAM - one battle screen. NT0 is
mostly blank (0A) with a status bar at row 10, so the enemy portraits must live
in NT1. This script prints both pages so the portrait region can be located.
"""
import collections
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
CAP = ROOT / ".workbuddy" / "tools" / "out" / "batch_final"

for stem in ("p0_f01200", "p5_try3", "p5_b0"):
    for page in ("nt0", "nt1"):
        p = CAP / (stem + "_" + page + ".csv")
        if not p.exists():
            continue
        rows = []
        for line in p.read_text(encoding="utf-8", errors="replace").splitlines():
            vals = [int(x, 16) for x in line.replace(",", " ").split() if x]
            if vals:
                rows.append(vals)
        if not rows:
            continue
        flat = [v for r in rows for v in r]
        c = collections.Counter(flat)
        print("=== %s %s ===" % (stem, page))
        print("  rows=%d distinct=%d top=%s"
              % (len(rows), len(c), " ".join("%02X:%d" % kv for kv in c.most_common(10))))
        for y in range(0, min(30, len(rows))):
            line = " ".join("%02X" % v for v in rows[y])
            if len(set(rows[y])) > 1:
                print("  row %2d: %s" % (y, line))
        print()
