#!/usr/bin/env python3
"""CL-221: verify the CL-220 byte-level CHR chain against the RUNTIME world-map capture.

Runtime truth available (captured by .workbuddy/tools/world_probe.py, emulator
research/tunshi-fc/工具链/nesemu.py):
  .workbuddy/tools/out/world_probe/world_chr.bin  (8192 B CHR-RAM)
  world_nt0.csv / world_nt1.csv / world_nt0_attr.txt / world_pal.txt
  world_meta.txt: frame=11878 ctrl=90 scroll=(32,144)

ctrl=0x90 => bit4 (BG pattern table) = 0 -> BG uses PT0 ($0000-$0FFF)
            bit3 (sprite pattern table) = 1 -> sprites use PT1

This script checks, against the runtime CHR-RAM:
  A) does PT1 $1000-$17FF equal the $DF93 source page (bank $0E, CPU $9400,
     mode1 = 8B source as plane0 + plane1 = $00)?
  B) does any candidate reconstruct PT0 $0000-$0FFF (the BG half actually in use)?
  C) does the runtime NT0 tile numbers fall inside the static world-grid CHR number
     domain (0x00-0x6E)? if not, the capture is NOT the 128x32 world map.
  D) are the runtime CHR bytes equal to the ROM CHR at some bank/cpu (search)?
"""
import importlib.util
import sys
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
prg = ROM.read_bytes()[16:]
chr_rt = (CAP / "world_chr.bin").read_bytes()


def bank_prg(bank, cpu):
    return bank * 0x2000 + (cpu - 0x8000)


def page_from_rom(bank, cpu, count, stride):
    src = bank_prg(bank, cpu)
    out = bytearray()
    for k in range(count):
        if stride == 16:
            out += prg[src + k * 16: src + k * 16 + 16]
        else:
            out += prg[src + k * 8: src + k * 8 + 8] + b"\x00" * 8
    return bytes(out)


def eq(a, b):
    return sum(1 for x, y in zip(a, b) if x == y) / max(len(a), 1)


def nz(a):
    return sum(1 for x in a if x)


print("runtime CHR-RAM size", len(chr_rt))
print("runtime PT0 $0000-$0FFF nonzero bytes:", nz(chr_rt[0x0000:0x1000]))
print("runtime PT1 $1000-$1FFF nonzero bytes:", nz(chr_rt[0x1000:0x2000]))
print()

print("=== A) $DF93 prediction vs runtime PT1 $1000-$17FF ===")
pred_df93 = page_from_rom(0x0E, 0x9400, 128, 8)
print("  byte-equal:", pred_df93 == chr_rt[0x1000:0x1800],
      "| equal ratio:", round(eq(pred_df93, chr_rt[0x1000:0x1800]), 6),
      "| pred nonzero:", nz(pred_df93), "| runtime nonzero:", nz(chr_rt[0x1000:0x1800]))
print("  first 32 runtime PT1:", chr_rt[0x1000:0x1020].hex(" "))
print("  first 32 pred      :", pred_df93[:32].hex(" "))
print()

print("=== B) candidate pages vs runtime PT0 (the BG half in use) ===")
CANDS = [
    ("bank$18 $8010 s16 (legacy)", 0x18, 0x8010, 128, 16),
    ("bank$18 $8010 s8", 0x18, 0x8010, 128, 8),
    ("bank$0E $9400 s8", 0x0E, 0x9400, 128, 8),
    ("bank$0E $9400 s16", 0x0E, 0x9400, 128, 16),
    ("bank$10 $8010 s16", 0x10, 0x8010, 128, 16),
    ("bank$12 $8010 s16", 0x12, 0x8010, 128, 16),
    ("bank$14 $8010 s16", 0x14, 0x8010, 128, 16),
    ("bank$16 $8010 s16", 0x16, 0x8010, 128, 16),
    ("bank$1E $B800 s8", 0x1E, 0xB800, 128, 8),
    ("bank$1E $B800 s16", 0x1E, 0xB800, 128, 16),
]
for label, bank, cpu, count, stride in CANDS:
    pred = page_from_rom(bank, cpu, count, stride)
    print("  %-28s PT0 eq=%.4f  PT1 eq=%.4f  pred_nz=%d"
          % (label, eq(pred, chr_rt[0x0000:0x1000]), eq(pred, chr_rt[0x1000:0x2000]), nz(pred)))
print()

print("=== C) runtime NT0 tile numbers vs static world-grid CHR domain 0x00-0x6E ===")
nt0 = []
for line in (CAP / "world_nt0.csv").read_text(encoding="utf-8").splitlines():
    nt0 += [int(x, 16) for x in line.split(",") if x.strip()]
nt1 = []
for line in (CAP / "world_nt1.csv").read_text(encoding="utf-8").splitlines():
    nt1 += [int(x, 16) for x in line.split(",") if x.strip()]
print("  NT0 entries:", len(nt0), "min", hex(min(nt0)), "max", hex(max(nt0)),
      "distinct", len(set(nt0)))
print("  in 0x00-0x6E:", sum(1 for x in nt0 if x <= 0x6E), "/", len(nt0))
print("  NT1 entries:", len(nt1), "min", hex(min(nt1)), "max", hex(max(nt1)),
      "distinct", len(set(nt1)))
print("  NT0 sample:", " ".join("%02X" % x for x in nt0[:32]))
print()

print("=== D) search ROM for the runtime PT0 page (2 KB exact match) ===")
target0 = chr_rt[0x0000:0x1000]
found = []
for bank in range(0, 0x40):
    for cpu in range(0x8000, 0xC000, 0x10):
        off = bank_prg(bank, cpu)
        if off + 0x1000 > len(prg):
            continue
        if prg[off:off + 0x1000] == target0:
            found.append((bank, cpu, off))
print("  exact 2KB matches:", [(hex(b), hex(c), hex(o)) for b, c, o in found] or "none")

# tile-granularity: how many 16B runtime tiles appear verbatim in the ROM?
tiles_rt = [chr_rt[i:i + 16] for i in range(0, 0x2000, 16)]
rom_tiles = {}
for off in range(0, len(prg) - 16):
    rom_tiles.setdefault(prg[off:off + 16], off)
hit = sum(1 for t in tiles_rt if any(t) and t in rom_tiles)
print("  runtime tiles found verbatim in ROM: %d / %d nonzero" % (hit, sum(1 for t in tiles_rt if any(t))))
