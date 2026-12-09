#!/usr/bin/env python3
"""CL-223: capture the REAL chapter-1 battle frame (纪灵 encounter).

Why a new probe: CL-223 established the existing corpus contains NO battle
frame - batch_final/p0_f01200 is the TITLE screen (諸葛孔明傳 logo + PUSH START
+ CAPCOM copyright) and every other capture in it is blank. The bridge-scene
captures (jl_map / zf2_*) also turned out to be the palace.

So the battle must be REACHED: title -> START -> story -> bridge -> 纪灵.

How to know we are in a battle (no image judgment needed): a battle screen has
NO title-screen text rows; it has a dense region of distinct BG tiles in the
upper half (portraits + status bars) while the background filler differs from
the title screen 0A fill; and the OAM carries combatant sprites. We detect
battle-like frames by NT statistics and snapshot EVERY candidate, so the final
pick can be verified by Codex afterwards.

Outputs per candidate: chr.bin, nt0.csv, nt1.csv, nt0_attr.txt, pal.txt,
oam.bin, meta.txt (frame, ctrl, scroll, NT stats, OAM tiles).
"""
import argparse
import hashlib
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
sys.path.insert(0, str(ROOT / "research" / "tunshi-fc" / "工具链"))
sys.path.insert(0, str(ROOT / "tools" / "rom_extract" / "chr_trace"))

from nesemu import NES          # noqa: E402
import romcfg                    # noqa: E402

BTN = {"A": 1, "B": 2, "SELECT": 4, "START": 8, "UP": 16, "DOWN": 32, "LEFT": 64, "RIGHT": 128}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / ".tmp" / "ch1-battle"))
    ap.add_argument("--max-frames", type=int, default=90000)
    args = ap.parse_args()
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    rom = romcfg.resolve_rom("replica")
    raw = Path(rom).read_bytes()
    nes = NES(raw, fixed_mode="A", trace=False)

    def press(btn, hold=8):
        nes.btn_script.append((nes.frame + 2, BTN[btn], hold))

    def has_box():
        return any(nes.vram[ty * 32] == 0x7D for ty in range(18, 26))

    def has_menu():
        return any(nes.vram[ty * 32 + tx] == 0x7B for ty in range(30) for tx in range(32))

    def nt0_rows():
        return [[nes.vram[ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def nt1_rows():
        return [[nes.vram[0x400 + ty * 32 + tx] for tx in range(32)] for ty in range(30)]

    def nt_stats():
        rows = nt0_rows()
        flat = [v for r in rows for v in r]
        distinct = len(set(flat))
        top = Counter(flat).most_common(1)[0][1] if flat else 0
        return distinct, top, len(flat)

    seen_sig = {}
    shots = [0]

    def maybe_capture(tag):
        distinct, top, total = nt_stats()
        sig = hashlib.md5(bytes(nes.vram[0:0x800])).hexdigest()[:10]
        if sig in seen_sig:
            return False
        seen_sig[sig] = tag
        if distinct < 40 or top > 0.80 * total:
            return False
        shots[0] += 1
        name = out / ("cand%02d_%s" % (shots[0], tag))
        (out / (name.name + "_chr.bin")).write_bytes(bytes(nes.chrram))
        (out / (name.name + "_pal.txt")).write_text(",".join("%02X" % v for v in nes.pal), encoding="utf-8")
        for pg, rows in ((0, nt0_rows()), (1, nt1_rows())):
            with (out / (name.name + "_nt%d.csv" % pg)).open("w", encoding="utf-8") as fo:
                for row in rows:
                    fo.write(",".join("%02X" % v for v in row) + "\n")
        (out / (name.name + "_nt0_attr.txt")).write_text(
            ",".join("%02X" % nes.vram[0x400 + 0x3C0 + i] for i in range(64)) + "\n", encoding="utf-8")
        (out / (name.name + "_oam.bin")).write_bytes(bytes(nes.oam))
        oamtiles = sorted(set(nes.oam[i * 4 + 1] for i in range(64)
                              if nes.oam[i * 4 + 1] != 0xFF and 0x08 < nes.oam[i * 4] < 0xEF))
        with (out / (name.name + "_meta.txt")).open("w", encoding="utf-8") as fo:
            fo.write("frame=%d ctrl=%02X scroll=(%d,%d) box=%s menu=%s nt_distinct=%d nt_top=%d sig=%s\n"
                     % (nes.frame, nes.ctrl, nes.scroll_x, nes.scroll_y,
                        has_box(), has_menu(), distinct, top, sig))
            fo.write("oam_tiles=%s\n" % " ".join("%02X" % t for t in oamtiles))
            fo.write("oam=" + bytes(nes.oam).hex() + "\n")
        print("[CAND] %s distinct=%d top=%d oam=%s"
              % (name.name, distinct, top, " ".join("%02X" % t for t in oamtiles)))
        return True

    print("=== TITLE -> game ===")
    # PROVEN opening sequence (from the established zf3_probe / world_probe
    # chains): START is only accepted after the logo settles, i.e. at frame 800,
    # NOT at frame 2. Pressing START too early leaves us on the title screen for
    # the whole run, which is exactly what CL-223 observed.
    for f, b in ((800, "START"), (1100, "A"), (1500, "A"), (1650, "A"),
                 (1800, "RIGHT"), (1900, "A")):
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
    print("[TITLE] frame=%d" % nes.frame)
    maybe_capture("after_start")

    # clear the 17 story pages + the imperial audience dialogue
    nobox = 0
    while nes.frame < 12000 and nes.frame < args.max_frames:
        nes.run_frames(1)
        if nes.frame % 55 == 0:
            press("B" if has_menu() else "A", 6)
        if has_box() or has_menu():
            nobox = 0
        else:
            nobox += 1
            if nobox >= 90:
                break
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
    print("[STORY] frame=%d candidates=%d" % (nes.frame, shots[0]))
    maybe_capture("after_story")

    for phase in range(24):
        for _ in range(70):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        press("DOWN", 12)
        for _ in range(34):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        if phase % 4 == 0:
            maybe_capture("walk%d_f%d" % (phase, nes.frame))
        if nes.frame >= args.max_frames:
            break
    print("[WALK] frame=%d candidates=%d" % (nes.frame, shots[0]))

    for phase in range(40):
        press("RIGHT", 12)
        for _ in range(34):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        for _ in range(40):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
        if phase % 3 == 0:
            maybe_capture("right%d_f%d" % (phase, nes.frame))
        if nes.frame >= args.max_frames:
            break
    print("[RIGHT] frame=%d candidates=%d" % (nes.frame, shots[0]))

    for phase in range(40):
        press("DOWN", 12)
        for _ in range(34):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)
        for _ in range(40):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
        if phase % 3 == 0:
            maybe_capture("down%d_f%d" % (phase, nes.frame))
        if nes.frame >= args.max_frames:
            break
    print("[DOWN] frame=%d candidates=%d" % (nes.frame, shots[0]))
    print("[DONE] %d distinct candidate screens captured -> %s" % (shots[0], out))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
