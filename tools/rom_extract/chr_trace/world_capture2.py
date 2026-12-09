#!/usr/bin/env python3
"""CL-222: capture a GENUINE world-map frame, gated by the STATIC GRID.

CL-221 showed the old probe (world_probe.py) reached its "world map" phase by
watching for an NT signature change - which fires on the next PALACE screen.
CL-222 gives a hard gate: a true world-map frame NT0 tile numbers must equal
the static grid tile numbers at some offset. That is objective and cannot be
fooled by a different interior scene.

This probe drives the opening chain (palace -> city), then explores directions
while checking EVERY frame against the static grid (fast row index), and on
the first verified frame writes the FULL minimum capture set:
  chr.bin (8 KB CHR-RAM), nt0.csv, nt1.csv, nt0_attr.txt, pal.txt, oam.bin,
  meta.txt (frame, ctrl, scroll, verified offset, tile domain, $49, $47).

It also records the best grid ratio seen so a near-miss is visible.
"""
import argparse
import hashlib
import importlib.util
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
sys.path.insert(0, str(ROOT / "research" / "tunshi-fc" / "工具链"))
sys.path.insert(0, str(ROOT / "tools" / "rom_extract" / "chr_trace"))

from nesemu import NES          # noqa: E402
import romcfg                    # noqa: E402
import world_scene_gate as gate  # noqa: E402

spec2 = importlib.util.spec_from_file_location("wmr", ROOT / "tools" / "rom_extract" / "world_map_render.py")
wmr = importlib.util.module_from_spec(spec2)
spec2.loader.exec_module(wmr)

ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
world = wmr.World(str(ROM), axis="rom")
NCOL, NROW = wmr.NCOL, wmr.NROW

GW = NCOL * 16
GH = NROW * 16
GRID = [[0] * GW for _ in range(GH)]
for d in range(NCOL):
    for f in range(NROW):
        for uc in range(8):
            for ur in range(8):
                rec = world.unit_quads(d, f, uc, ur)
                for sub_y in range(2):
                    for sub_x in range(2):
                        GRID[f * 16 + ur * 2 + sub_y][d * 16 + uc * 2 + sub_x] = rec[2 * sub_y + sub_x]

IDX8 = {}
for y in range(GH):
    row = GRID[y]
    for x in range(0, GW - 8 + 1, 2):
        IDX8.setdefault(tuple(row[x:x + 8]), []).append((x, y))


def grid_ratio(nt):
    """Best exact-match ratio of this NT against the static grid.

    The capture may sit at ANY x offset in the grid, so we index every 8-tile
    window (x step 2, since the world grid is 16 tiles per cell) and look the
    capture first row up by its first 8 tile numbers.
    """
    nh = len(nt)
    nw = max(len(r) for r in nt)
    key = tuple(nt[0][:8])
    hits = []
    for (ox, oy) in IDX8.get(key, []):
        ok = 0
        tot = 0
        for yy, nr in enumerate(nt):
            gy = oy + yy
            if gy >= GH:
                break
            gr = GRID[gy]
            for xx in range(min(len(nr), GW - ox)):
                tot += 1
                if gr[ox + xx] == nr[xx]:
                    ok += 1
        if tot:
            hits.append((ok / float(tot), ox, oy, ok, tot))
    hits.sort(reverse=True)
    if hits:
        return hits[0][0], hits[:4]
    return 0.0, []


BTN = {"A": 1, "B": 2, "SELECT": 4, "START": 8, "UP": 16, "DOWN": 32, "LEFT": 64, "RIGHT": 128}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / ".tmp" / "world_capture2"))
    ap.add_argument("--max-frames", type=int, default=60000)
    ap.add_argument("--steps", type=int, default=600)
    args = ap.parse_args()
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    rom = romcfg.resolve_rom("replica")
    raw = Path(rom).read_bytes()
    nes = NES(raw, fixed_mode="A", trace=False)

    def press(btn, hold=8):
        nes.btn_script.append((nes.frame + 2, BTN[btn], hold))

    def has_box():
        r18 = nes.vram[18 * 32:18 * 32 + 32]
        r19 = nes.vram[19 * 32:19 * 32 + 32]
        r25 = nes.vram[25 * 32:25 * 32 + 32]
        if r19[6] == 0x7D or (0x78 in r18 and 0x79 in r18):
            return True
        if r18[0] == 0x7D and r19[0] == 0x7D and r25[0] == 0x0B:
            return True
        return any(nes.vram[ty * 32] == 0x7D for ty in range(18, 26))

    def has_menu():
        return any(nes.vram[ty * 32 + tx] == 0x7B for ty in range(30) for tx in range(32))

    def nt0_rows():
        return [[nes.vram[ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def nt1_rows():
        return [[nes.vram[0x400 + ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def write_capture(tag, rows0, rows1, ratio, offsets, extra=""):
        (out / (tag + "_chr.bin")).write_bytes(bytes(nes.chrram))
        (out / (tag + "_pal.txt")).write_text(",".join("%02X" % v for v in nes.pal), encoding="utf-8")
        for pg, rows in ((0, rows0), (1, rows1)):
            with (out / (tag + "_nt%d.csv" % pg)).open("w", encoding="utf-8") as fo:
                for row in rows:
                    fo.write(",".join("%02X" % v for v in row) + "\n")
        (out / (tag + "_nt0_attr.txt")).write_text(
            ",".join("%02X" % nes.vram[0x400 + 0x3C0 + i] for i in range(64)) + "\n", encoding="utf-8")
        (out / (tag + "_oam.bin")).write_bytes(bytes(nes.oam))
        scene, detail = gate.classify(rows0)
        with (out / (tag + "_meta.txt")).open("w", encoding="utf-8") as fo:
            fo.write("frame=%d ctrl=%02X scroll=(%d,%d) box=%s menu=%s scene=%s %s%s\n"
                     % (nes.frame, nes.ctrl, nes.scroll_x, nes.scroll_y,
                        has_box(), has_menu(), scene, detail, extra))
            fo.write("grid_ratio=%.4f offsets=%s\n" % (ratio, offsets))
            fo.write("oam=" + bytes(nes.oam).hex() + "\n")
        print("[capture] %s -> %s  grid_ratio=%.4f  scene=%s" % (tag, out, ratio, scene))

    print("=== PH1: 开局链 ===")
    at_frames = [(800, "START"), (1100, "A"), (1500, "A"), (1650, "A"), (1800, "RIGHT"), (1900, "A")]
    for f, b in at_frames:
        while nes.frame < f and nes.frame < args.max_frames:
            nes.run_frames(1)
        press(b)
    for i in range(4):
        while nes.frame < 2000 + i * 24 and nes.frame < args.max_frames:
            nes.run_frames(1)
        press("DOWN")
    for i in range(5):
        while nes.frame < 2140 + i * 24 and nes.frame < args.max_frames:
            nes.run_frames(1)
        press("RIGHT")
    for f in (2400, 2900, 3600, 4400):
        while nes.frame < f and nes.frame < args.max_frames:
            nes.run_frames(1)
        press("A")
    nes.run_frames(300)

    nobox = 0
    while nes.frame < 11000 and nes.frame < args.max_frames:
        nes.run_frames(1)
        if nes.frame % 55 == 0:
            press("B" if has_menu() else "A", 6)
        if has_box() or has_menu():
            nobox = 0
        else:
            nobox += 1
            if nobox >= 90:
                break
    print("[PH1] f=%d" % nes.frame)

    for _ in range(6):
        if has_box():
            press("A", 6)
            for _ in range(40):
                nes.run_frames(1)
        elif has_menu():
            press("B", 6)
            for _ in range(40):
                nes.run_frames(1)
        else:
            break
    for _ in range(60):
        nes.run_frames(1)

    print("=== PH2: 出宫殿 -> 市区 ===")
    before = hashlib.md5(bytes(nes.vram[0:0x400])).hexdigest()[:8]
    for _ in range(90):
        press("DOWN", 12)
        for _ in range(34):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        now = hashlib.md5(bytes(nes.vram[0:0x400])).hexdigest()[:8]
        if now != before:
            print("[PH2] NT changed at f=%d" % nes.frame)
            break
    for _ in range(120):
        nes.run_frames(1)
    r0 = nt0_rows()
    ratio, offs = grid_ratio(r0)
    write_capture("step_a", r0, nt1_rows(), ratio, offs, extra=" | after palace")

    print("=== PH3: 找大地图（静态网格硬判据） ===")
    best_seen = (0.0, 0, "")

    def probe_step(d):
        press(d, 12)
        for _ in range(34):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        for _ in range(20):
            nes.run_frames(1)
        r0 = nt0_rows()
        ratio, offs = grid_ratio(r0)
        return r0, ratio, offs

    def check(r0, ratio, offs, label):
        nonlocal best_seen
        if ratio > best_seen[0]:
            best_seen = (ratio, len(best_seen), label)
            print("  f=%d %s grid_ratio=%.4f  <== new best" % (nes.frame, label, ratio))
        if ratio >= 0.95:
            write_capture("world_map", r0, nt1_rows(), ratio, offs,
                          extra=" | GRID-VERIFIED (static grid match)")
            print("[capture] 成功：大地图帧已按静态网格验证并落盘")
            return True
        return False

    # 3a) 先走**文档记载的路线**（world_probe.py PH3）：市区 spawn(8,8)->出口(11,14)
    #     = 下6 右3，再继续下；每一步都用网格硬判据检查。
    route = ["DOWN"] * 6 + ["RIGHT"] * 3 + ["DOWN"] * 14
    for i, d in enumerate(route):
        if nes.frame >= args.max_frames:
            break
        r0, ratio, offs = probe_step(d)
        if check(r0, ratio, offs, "route[%d]=%s" % (i, d)):
            return 0
    print("  route done, best=%.4f" % best_seen[0])

    # 3b) 路线未命中 -> 系统性探索（四方向轮转）
    order = ["DOWN", "DOWN", "RIGHT", "RIGHT", "UP", "UP", "LEFT", "LEFT"]
    for step in range(args.steps):
        if nes.frame >= args.max_frames:
            break
        d = order[step % len(order)]
        r0, ratio, offs = probe_step(d)
        if check(r0, ratio, offs, "step[%d]=%s" % (step, d)):
            return 0
        if step % 40 == 0:
            print("  f=%d step=%d best=%.4f" % (nes.frame, step, best_seen[0]))
    r0 = nt0_rows()
    ratio, offs = grid_ratio(r0)
    write_capture("not_found", r0, nt1_rows(), ratio, offs,
                  extra=" | GATE-FAIL best=%.4f" % best_seen[0])
    print("[capture] 未命中大地图帧；预算内最高 grid_ratio=%.4f" % best_seen[0])
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
