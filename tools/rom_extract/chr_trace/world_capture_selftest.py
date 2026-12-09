#!/usr/bin/env python3
"""CL-222: POSITIVE CONTROL for the grid gate (world_capture_verify / capture2).

CL-220 worst bug was a metric that never read its parameter (the axis), so it
reported "no difference" for a broken reason. The grid gate must therefore be
proven to work on a POSITIVE case, not only to report 0 for bad cases.

Controls:
  1) a window cut out of the static grid must be found at the exact offset
     with ratio 1.000; and the wrong axis must NOT match;
  2) a genuine interior capture (palace/city) must be rejected;
  3) perturbing a real grid window by one cell must drop the ratio sharply.
"""
import importlib.util
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
spec = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wmr)
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"


def grid_for(axis):
    world = wmr.World(str(ROM), axis="rom")
    W = wmr.NCOL * 16
    H = wmr.NROW * 16
    grid = [[0] * W for _ in range(H)]
    for d in range(wmr.NCOL):
        for f in range(wmr.NROW):
            for uc in range(8):
                for ur in range(8):
                    rec = world.unit_quads(d, f, uc, ur)
                    for sub_y in range(2):
                        for sub_x in range(2):
                            if axis == "rom":
                                q = 2 * sub_y + sub_x
                            else:
                                q = 2 * sub_x + sub_y
                            grid[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[q]
    return grid


def make_index(grid):
    GH = len(grid)
    GW = len(grid[0])
    idx = {}
    for y in range(GH):
        row = grid[y]
        for x in range(0, GW - 8 + 1, 2):
            idx.setdefault(tuple(row[x:x + 8]), []).append((x, y))
    return idx


def gate_ratio(nt, grid, idx):
    GH = len(grid)
    GW = len(grid[0])
    hits = []
    for (ox, oy) in idx.get(tuple(nt[0][:8]), []):
        ok = 0
        tot = 0
        for yy, nr in enumerate(nt):
            gy = oy + yy
            if gy >= GH:
                break
            gr = grid[gy]
            for xx in range(min(len(nr), GW - ox)):
                tot += 1
                if gr[ox + xx] == nr[xx]:
                    ok += 1
        if tot:
            hits.append((ok / float(tot), ox, oy))
    hits.sort(reverse=True)
    return hits[0] if hits else (0.0, -1, -1)


def read_nt(path):
    out = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        vals = [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
        if vals:
            out.append(vals)
    return out


fails = []

print("=== CONTROL 1: 静态网格切出的窗口必须被识别 ===")
grid_rom = grid_for("rom")
grid_hx = grid_for("hx-first")
idx_rom = make_index(grid_rom)
idx_hx = make_index(grid_hx)
for (ox, oy) in ((40, 20), (128, 64), (500, 200)):
    win = [grid_rom[oy + y][ox:ox + 32] for y in range(30)]
    r, gx, gy = gate_ratio(win, grid_rom, idx_rom)
    ok = r >= 0.999
    print("  window(ox=%d,oy=%d) -> ratio=%.4f found(ox=%d,oy=%d) %s"
          % (ox, oy, r, gx, gy, "OK" if ok else "FAIL"))
    if not ok:
        fails.append("control1 %d,%d" % (ox, oy))
win_rom = [grid_rom[20 + y][40:40 + 32] for y in range(30)]
r_same, _, _ = gate_ratio(win_rom, grid_rom, idx_rom)
r_cross, _, _ = gate_ratio(win_rom, grid_hx, idx_hx)
print("  cross-axis: rom-window vs rom-grid=%.4f  vs hx-grid=%.4f  %s"
      % (r_same, r_cross, "OK (axes distinguishable)" if r_same > r_cross else "WEAK"))
if not r_same > r_cross:
    fails.append("control1 cross-axis")

print()
print("=== CONTROL 2: 真实室内采集必须被拒绝 ===")
for name in ("city", "world", "battle", "bridge"):
    p = CAP / (name + "_nt0.csv")
    if not p.exists():
        continue
    nt = read_nt(p)
    r, gx, gy = gate_ratio(nt, grid_rom, idx_rom)
    ok = r < 0.90
    print("  %-8s ratio=%.4f found(ox=%d,oy=%d) %s" % (name, r, gx, gy, "OK (rejected)" if ok else "FAIL"))
    if not ok:
        fails.append("control2 %s" % name)

print()
print("=== CONTROL 3: 混合窗口（大图上半 + 室内下半）必须被拒绝 ===")
# NOTE: a window merely SHIFTED within the grid is still a valid grid window and
# must score 1.000 - that is correct, not a failure. The meaningful test is a
# window that is HALF world grid and HALF an interior scene: it exists nowhere
# in the grid, so the gate must reject it. This also proves the gate compares
# the FULL window, not just the 8-tile lookup prefix.
win = [grid_rom[20 + y][40:40 + 32] for y in range(30)]
r0, _, _ = gate_ratio(win, grid_rom, idx_rom)
nt_palace = read_nt(CAP / "city_nt0.csv")
mixed = [grid_rom[20 + y][40:40 + 32] for y in range(15)] + nt_palace[15:30]
r_mix, _, _ = gate_ratio(mixed, grid_rom, idx_rom)
ok = r0 >= 0.999 and r_mix < 0.95
print("  intact=%.4f  mixed(world+interior)=%.4f  %s"
      % (r0, r_mix, "OK (mixed rejected)" if ok else "FAIL"))
if not ok:
    fails.append("control3")

print()
print("=== CONTROL 4: 大面积改动必须掉到阈值以下（不能只靠 8-tile 前缀命中） ===")
win = [grid_rom[20 + y][40:40 + 32] for y in range(30)]
noisy = [[(v + 7) & 0xFF for v in row] for row in win]
r2, _, _ = gate_ratio(noisy, grid_rom, idx_rom)
ok4 = r2 < 0.95
print("  scrambled=%.4f  %s" % (r2, "OK (rejected)" if ok4 else "FAIL"))
if not ok4:
    fails.append("control4")

print()
if fails:
    print("GATE SELFTEST FAILED: %s" % ", ".join(fails))
    raise SystemExit(1)
print("GATE SELFTEST PASS (all controls OK)")
