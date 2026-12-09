#!/usr/bin/env python3
"""CL-222: VERIFY any runtime capture as a true world-map frame.

This is the decisive tool the project lacked. With the axis settled (rom =
q = 2*row+col, byte-level) and the 128x32 static grid decoded, a genuine
world-map frame has a UNIQUE signature: its NT0 tile numbers must equal the
static grid tile numbers at the corresponding offset.

Verification (no heuristics, no pixel work):
  a true world-map frame scores ~1.000 against the grid at the right offset;
  any other scene scores far lower. Moreover a true frame matches at MULTIPLE
  offsets (the map repeats), which is itself a strong signature.

Usage: python world_capture_verify.py <capture_dir> [<capture_dir> ...]
"""
import importlib.util
import re
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW


def build_grid():
    W = NCOL * 16
    H = NROW * 16
    grid = [[0] * W for _ in range(H)]
    for d in range(NCOL):
        for f in range(NROW):
            for uc in range(8):
                for ur in range(8):
                    rec = world.unit_quads(d, f, uc, ur)
                    for sub_y in range(2):
                        for sub_x in range(2):
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[2 * sub_y + sub_x]
    return grid


GRID = build_grid()
GW = len(GRID[0])
GH = len(GRID)
print("static grid: %d x %d tiles" % (GW, GH))
print()


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


def matches_at(nt, ox, oy):
    ok = 0
    tot = 0
    for y, nr in enumerate(nt):
        gy = oy + y
        if gy < 0 or gy >= GH:
            continue
        gr = GRID[gy]
        for x in range(min(len(nr), GW - ox)):
            if ox + x < 0:
                continue
            tot += 1
            if gr[ox + x] == nr[x]:
                ok += 1
    if not tot:
        return 0.0, 0, 0
    return ok / float(tot), ok, tot


def build_row_index():
    """Index grid rows by their 32-tuple so a capture can be located by lookup.

    The capture NT0 is 32 columns wide, so the grid row that starts a match is
    uniquely identified by its first 32 tile numbers. We index every grid row
    by the tuple of its first 32 entries and also by 8-entry prefixes, which
    lets us find candidates without an O(offsets) scan per capture.
    """
    idx32 = {}
    idx8 = {}
    for y in range(GH):
        row = GRID[y]
        idx32.setdefault(tuple(row[:32]), []).append(y)
        for x in range(0, GW - 32 + 1, 8):
            idx8.setdefault(tuple(row[x:x + 8]), []).append((x, y))
    return idx32, idx8


IDX32, IDX8 = build_row_index()


def verify(nt):
    """Fast verify: locate the capture in the grid via row-tuple lookup.

    A true world frame matches the grid EXACTLY at its offset, so the first
    capture row must equal a grid row exactly. We look that up, then verify the
    following rows. We also count offsets where >=90% of cells agree, using the
    8-prefix index to find candidates quickly.
    """
    nh = len(nt)
    nw = max(len(r) for r in nt)
    key = tuple(nt[0][:nw])
    hits = []
    # exact first-row match
    for y in IDX32.get(key, []):
        r, ok, tot = matches_at(nt, 0, y)
        if r >= 0.90:
            hits.append((r, 0, y, ok, tot))
    # near matches: use the 8-prefix index to enumerate plausible offsets
    prefix = tuple(nt[0][:8])
    cands = set()
    for (x, y) in IDX8.get(prefix, []):
        for oy in range(max(0, y - 40), min(GH - nh + 1, y + 41) + 1):
            cands.add((x, oy))
    for (ox, oy) in cands:
        r, ok, tot = matches_at(nt, ox, oy)
        if r >= 0.90:
            hits.append((r, ox, oy, ok, tot))
    hits = sorted(set(hits), reverse=True)
    if hits:
        return hits[0][0], hits[:8], len(hits)
    best = (0.0, 0, 0, 0, 0)
    for (ox, oy) in list(cands)[:400]:
        r, ok, tot = matches_at(nt, ox, oy)
        if r > best[0]:
            best = (r, ox, oy, ok, tot)
    return best[0], [], 0


def scan_dir(root):
    nts = sorted(root.rglob("*_nt0.csv"))
    if not nts:
        print("%s: no nt0.csv" % root)
        return
    print("=== %s (%d captures) ===" % (root, len(nts)))
    rows = []
    for nt in nts:
        try:
            nt_rows = read_nt(nt)
        except Exception:
            continue
        if not nt_rows:
            continue
        vals = [v for row in nt_rows for v in row]
        dom = max(vals) <= 0x7F
        r, hits, nhits = verify(nt_rows)
        rows.append((r, nhits, nt, hits, dom))
    rows.sort(reverse=True)
    for r, nhits, nt, hits, dom in rows[:12]:
        top = hits[0] if hits else (0, 0, 0, 0, 0)
        print("  %-46s ratio=%.4f  offsets>=0.9: %-4d  worlddomain=%s  best=(ox=%d,oy=%d)"
              % (nt.parent.name + "/" + nt.name, r, nhits, dom, top[1], top[2]))
    print()


for a in sys.argv[1:]:
    p = Path(a)
    if p.is_dir():
        scan_dir(p)
    elif p.is_file() and p.name.endswith("_nt0.csv"):
        nt_rows = read_nt(p)
        r, hits, nhits = verify(nt_rows)
        print("%s ratio=%.4f offsets>=0.9: %d" % (p, r, nhits))
        for h in hits[:5]:
            print("   ratio=%.4f ox=%d oy=%d (%d/%d)" % h)
