#!/usr/bin/env python3
"""CL-221: capture a GENUINE world-map frame from the emulator.

Why a new probe
--------------
The old .workbuddy/tools/world_probe.py reached its "world map" phase by
watching for an NT signature change. The palace has several screens, so that
trigger fires on the next palace screen, not on the world map (CL-221 proved
city/world/g_world all match xuzhou_palace at 0.85/0.65/0.65).

This probe replaces that trigger with a HARD tile-number-domain gate
(tools/rom_extract/chr_trace/world_scene_gate.py):
  palace interior uses tile numbers 0x80..0xDC
  static world grid  uses CHR numbers 0x00..0x6E
Those domains do not overlap, so the gate cannot be fooled by a palace screen
or by an all-zero transition screen.

It drives the same opening chain as world_probe.py (palace -> city -> world),
but every captured NT is gated, and the first frame that passes the gate is
written out together with the full minimum capture set:
  chr.bin (8 KB CHR-RAM), nt0.csv, nt1.csv, nt0_attr.txt, pal.txt,
  oam.bin, meta.txt (frame, ctrl, scroll, tile domain, $49, $47).

Usage: python world_capture.py [--out DIR] [--max-frames N]
"""
import argparse
import hashlib
import os
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
sys.path.insert(0, str(ROOT / "research" / "tunshi-fc" / "工具链"))
sys.path.insert(0, str(ROOT / "tools" / "rom_extract" / "chr_trace"))

from nesemu import NES          # noqa: E402
import romcfg                    # noqa: E402
import world_scene_gate as gate  # noqa: E402

BTN = {"A": 1, "B": 2, "SELECT": 4, "START": 8, "UP": 16, "DOWN": 32, "LEFT": 64, "RIGHT": 128}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / ".tmp" / "world_capture"))
    ap.add_argument("--max-frames", type=int, default=40000)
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

    def nt_rows(page):
        base = page * 0x400
        return [[nes.vram[base + ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def nt0_csv_rows():
        return [[nes.vram[ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def write_capture(tag, rows0, rows1, extra=""):
        base = out / tag
        base.write_bytes(bytes(nes.chrram))
        (out / (tag + "_chr.bin")).write_bytes(bytes(nes.chrram))
        (out / (tag + "_pal.txt")).write_text(",".join("%02X" % v for v in nes.pal), encoding="utf-8")
        for pg, rows in ((0, rows0), (1, rows1)):
            with (out / (tag + "_nt%d.csv" % pg)).open("w", encoding="utf-8") as fo:
                for row in rows:
                    fo.write(",".join("%02X" % v for v in row) + "\n")
        with (out / (tag + "_nt0_attr.txt")).open("w", encoding="utf-8") as fo:
            fo.write(",".join("%02X" % nes.vram[0x400 + 0x3C0 + i] for i in range(64)) + "\n")
        (out / (tag + "_oam.bin")).write_bytes(bytes(nes.oam))
        scene, detail = gate.classify(rows0)
        with (out / (tag + "_meta.txt")).open("w", encoding="utf-8") as fo:
            fo.write("frame=%d ctrl=%02X scroll=(%d,%d) box=%s menu=%s scene=%s %s%s\n"
                     % (nes.frame, nes.ctrl, nes.scroll_x, nes.scroll_y,
                        has_box(), has_menu(), scene, detail, extra))
            fo.write("oam=" + bytes(nes.oam).hex() + "\n")
        print("[capture] %s -> %s (scene=%s %s)" % (tag, out, scene, detail))

    print("=== PH1: 开局链到宫殿 ===")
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

    print("=== PH2: 出宫殿 ===")
    before = hashlib.md5(bytes(nes.vram[0:0x400])).hexdigest()[:8]
    for _ in range(80):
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
    r0 = nt0_csv_rows()
    r1 = nt_rows(1)
    write_capture("step_a", r0, r1)

    print("=== PH3: 找大地图（号域硬判据） ===")
    found = False
    steps = 0
    while steps < 400 and nes.frame < args.max_frames:
        for d in ("DOWN", "RIGHT", "LEFT", "UP"):
            press(d, 12)
            for _ in range(34):
                nes.run_frames(1)
                if has_box():
                    press("A", 6)
                elif has_menu():
                    press("B", 6)
            steps += 1
            for _ in range(20):
                nes.run_frames(1)
            r0 = nt0_csv_rows()
            scene, detail = gate.classify(r0)
            if gate.looks_like_world(r0):
                r1 = nt_rows(1)
                write_capture("world_map", r0, r1,
                             extra=" | GATE-PASS tile-domain=0x00-0x6E")
                found = True
                break
            if scene == "palace" and steps % 25 == 0:
                print("  f=%d still palace (%s)" % (nes.frame, detail))
        if found:
            break
    if not found:
        r0 = nt0_csv_rows()
        r1 = nt_rows(1)
        write_capture("not_found", r0, r1, extra=" | GATE-FAIL no world-map frame within budget")
        print("[capture] 未找到大地图帧（预算 %d 帧，步数 %d）" % (args.max_frames, steps))
        return 2
    print("[capture] 成功：大地图帧已落盘")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
