#!/usr/bin/env python3
"""CL-221b: two runtime-truth questions, answered against the emulator captures.

Q1) Is runtime PT1 $1000-$17FF the $DF93 page (bank $0E, CPU $9400, mode1)?
    Compare tile-by-tile, and locate each runtime tile verbatim in the ROM to
    see whether all 128 tiles come from one contiguous 8B-stride run.

Q2) Which existing capture IS the 128x32 world map?
    The static world-grid decode yields CHR numbers 0x00-0x6E (95 distinct).
    A real world-map runtime frame must show NT tile numbers largely inside
    that domain. Scan every capture NT0 CSV in the repo and report coverage.
"""
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
CAP = ROOT / ".workbuddy" / "tools" / "out" / "world_probe"
prg = ROM.read_bytes()[16:]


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


print("=== Q1: runtime PT1 $1000-$17FF vs $DF93 prediction (bank $0E, $9400, mode1) ===")
chr_rt = (CAP / "world_chr.bin").read_bytes()
rt = chr_rt[0x1000:0x1800]
pred = page_from_rom(0x0E, 0x9400, 128, 8)
print("  full-page equal ratio: %.4f" % (sum(1 for a, b in zip(rt, pred) if a == b) / len(rt)))
nzmask = [i for i, v in enumerate(rt) if v]
print("  equal ratio on runtime-nonzero bytes: %.4f (%d bytes)"
      % (sum(1 for i in nzmask if rt[i] == pred[i]) / max(len(nzmask), 1), len(nzmask)))
print("  tile-level (16B) identical: %d / 128" % sum(1 for k in range(128) if rt[k * 16:k * 16 + 16] == pred[k * 16:k * 16 + 16]))
print("  tile-level (8B plane0) identical: %d / 128" % sum(1 for k in range(128) if rt[k * 16:k * 16 + 8] == pred[k * 16:k * 16 + 8]))
for k in range(6):
    print("   tile%-3d rt=%s" % (k, rt[k * 16:k * 16 + 16].hex(" ")))
    print("           pr=%s" % pred[k * 16:k * 16 + 16].hex(" "))

# locate each runtime plane0 (8B) in ROM, report if contiguous 8B stride
print("  --- locate runtime plane0 (8B) in ROM ---")
idx = {}
for off in range(len(prg) - 8):
    idx.setdefault(prg[off:off + 8], off)
runs = []
for k in range(128):
    t = rt[k * 16:k * 16 + 8]
    if not any(t):
        continue
    off = idx.get(t)
    runs.append((k, off))
hit = [r for r in runs if r[1] is not None]
print("  plane0 found in ROM: %d / %d nonzero tiles" % (len(hit), len(runs)))
if len(hit) >= 8:
    ks = [k for k, _ in hit]
    offs = [o for _, o in hit]
    contig = sum(1 for i in range(1, len(hit)) if offs[i] == offs[i - 1] + 8 and ks[i] == ks[i - 1] + 1)
    print("  consecutive 8B-stride runs: %d of %d adjacent pairs" % (contig, len(hit) - 1))
    print("  first hits (tile, prg offset):", [(k, hex(o)) for k, o in hit[:12]])
    if hit:
        base = hit[0][1]
        print("  implied source base prg=0x%06X; expected $DF93 prg=0x1D400" % base)

print()
print("=== Q2: which capture is the 128x32 world map? (NT0 tile numbers in 0x00-0x6E) ===")
roots = [ROOT / ".workbuddy" / "tools" / "out", ROOT / ".tmp" / "mesen_out"]
files = []
for root in roots:
    if root.exists():
        files += list(root.rglob("*_nt0.csv")) + list(root.rglob("nt0.csv"))
print("  candidate NT0 csv files:", len(files))
rows = []
for f in files:
    try:
        vals = []
        for line in f.read_text(encoding="utf-8", errors="replace").splitlines():
            vals += [int(x, 16) for x in re.split(r"[,\s]+", line.strip()) if x]
    except Exception:
        continue
    if not vals:
        continue
    inrange = sum(1 for v in vals if v <= 0x6E)
    rows.append((inrange / len(vals), len(set(vals)), len(vals), str(f)))
rows.sort(reverse=True)
for cov, dist, n, path in rows[:15]:
    print("  cov=%.3f distinct=%-3d n=%-5d %s" % (cov, dist, n, path.replace(str(ROOT), ".")))
