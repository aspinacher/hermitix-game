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

    # ---- movement phase -------------------------------------------------
    # Objective scene tracking (no image judgment): world_scene_gate.classify
    # splits the NT tile-number domain into world (<=0x7F) vs interior (>=0x80).
    # We also track the scroll position, because the palace is a vertical map:
    # leaving it means scroll_y grows past the palace rows.
    import world_scene_gate as gate

    scene_hist = []
    last_scene = None

    def scene_now():
        s, detail = gate.classify(nt0_rows())
        return s, detail

    def note(tag):
        nonlocal last_scene
        s, detail = scene_now()
        if s != last_scene:
            scene_hist.append((nes.frame, tag, s, detail))
            print("[SCENE] f=%d %s -> %s (%s)" % (nes.frame, tag, s, detail))
            last_scene = s
        return s

    def clear_ui(frames=40):
        """Dismiss dialogue boxes and event prompts so movement input is not
        eaten.

        CL-223 / Codex diagnosis of the stuck frame: the player was inside the
        御前 (Emperor) dialogue EVENT - in that state the game swallows all
        directional input, so scroll_y never moves no matter how long DOWN is
        held. The event only ends when A is pressed through every page AND the
        window is closed.

        Also: the right-hand COMMAND MENU (对话/调查/队列/武将/道具/谋略) is open
        in the palace scene. It is toggled with START and is closed with B.
        While it is open, directional input does not move the player either - so
        it MUST be closed before walking.
        """
        a_tries = 0
        for _ in range(frames):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
                a_tries += 1
            elif has_menu():
                # A completes the event; B closes the command menu. Try A first
                # (pressing B on the 关羽 join event cancels it and re-triggers
                # it forever), then fall back to B for the command menu.
                if a_tries < 6:
                    press("A", 6)
                    a_tries += 1
                else:
                    press("B", 6)
                    a_tries = 0
            else:
                a_tries = 0

    def move(direction, hold=70, settle=16):
        """Sustained hold. The NES walk speed is ~1 px/frame, so a 12-frame
        tap every 76 frames (16% duty cycle) barely moves the player - the
        palace is 58 logical rows deep and needs ~700 px of downward walking.
        """
        press(direction, hold)
        clear_ui(settle)

    def solve_guan_yu():
        """The 关羽 join event is a HARD GATE (docs 阶段总结-2026-12-07 ⑦⑧):
        standing on the trigger cell re-opens the event as soon as it closes,
        so A-mashing freezes the player there. The documented escape is:
        walk to 关羽, press A to start the dialogue, advance SLOWLY page by
        page (not a mash), then answer the yes/no prompt with a direction key
        + A.
        """
        print("[GY] handling 关羽 event")
        for _ in range(40):
            nes.run_frames(1)
            if not has_box() and not has_menu():
                break
            # advance one page per ~20 frames: slow enough that the event does
            # not re-trigger while we are still inside it
            press("A", 4)
            nes.run_frames(20)
        # the yes/no prompt: answer with a direction key then A
        for d in ("UP", "DOWN", "LEFT", "RIGHT"):
            press(d, 4)
            nes.run_frames(10)
            press("A", 6)
            nes.run_frames(20)
            if not has_box() and not has_menu():
                print("[GY] answered with %s" % d)
                break
        for _ in range(30):
            nes.run_frames(1)
            if has_box():
                press("A", 6)
            elif has_menu():
                press("B", 6)

    print("=== MOVE: leave palace -> city -> bridge ===")
    # The palace is a tall vertical map (58 logical rows, exit row 57). The
    # proven walk series replica_story4/wk001..wk015 shows scroll_y advancing
    # 0 -> 224 while the player (x=128) walks DOWN, so DOWN is the way out.
    # But after the story the player is already at scroll_y=224 (bottom of the
    # screen) and DOWN cannot advance further - the exit is the walk UP to the
    # south corridor. So: go UP first to reach the palace entrance, then walk
    # DOWN through the whole palace.
    plans = []
    for _ in range(14):
        plans.append("UP")
    for _ in range(40):
        plans.append("DOWN")
    for _ in range(16):
        plans.append("RIGHT")
    for _ in range(22):
        plans.append("DOWN")
    for _ in range(16):
        plans.append("RIGHT")
    for _ in range(22):
        plans.append("DOWN")

    stuck = 0
    last_pos = (nes.scroll_x, nes.scroll_y)
    for i, d in enumerate(plans):
        if nes.frame >= args.max_frames:
            break
        move(d)
        clear_ui(24)
        # the 关羽 gate: when a dialogue box is up, answer it properly
        if has_box():
            solve_guan_yu()
        s = note("plan%d_%s" % (i, d))
        if i % 3 == 0 or s == "world":
            maybe_capture("plan%d_%s_f%d" % (i, d, nes.frame))
        if i % 8 == 0:
            print("[MOVE] step=%d dir=%s f=%d scroll=(%d,%d) scene=%s box=%s menu=%s"
                  % (i, d, nes.frame, nes.scroll_x, nes.scroll_y, s, has_box(), has_menu()))
        cur = (nes.scroll_x, nes.scroll_y)
        if cur == last_pos:
            stuck += 1
        else:
            stuck = 0
            last_pos = cur
        if s == "world":
            print("[MOVE] reached world domain at frame %d" % nes.frame)
            break
        if stuck >= 6:
            # The command menu (START-toggled) blocks movement. Codex confirmed
            # it is open in the palace scene. Close it with START (the game
            # toggles it) and with B as a fallback, then retry the direction.
            print("[MOVE] stuck at scroll=%s; closing command menu" % (cur,))
            press("START", 6)
            for _ in range(20):
                nes.run_frames(1)
            press("B", 6)
            for _ in range(20):
                nes.run_frames(1)
            move(d, 60, 20)
            stuck = 0
    print("[MOVE] frame=%d scroll=(%d,%d) candidates=%d scene_hist=%s"
          % (nes.frame, nes.scroll_x, nes.scroll_y, shots[0],
             " -> ".join("%s@%d" % (h[2], h[0]) for h in scene_hist)))

    print("[DONE] %d distinct candidate screens captured -> %s" % (shots[0], out))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
