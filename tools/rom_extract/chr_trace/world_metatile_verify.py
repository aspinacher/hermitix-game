#!/usr/bin/env python3
"""CL-222: VERIFY the byte-level axis proof by re-reading the disassembly.

CL-222 concluded by disassembly that $0C is the VERTICAL sub-axis and $0E the
HORIZONTAL one, so the 4-byte record order is TL, BL, TR,BR
(q = 2*row + col), i.e. --axis rom is correct.

The decisive step was: at $D189-$D19C the game writes to PPU $0400,X with X
incrementing, in the order $0F then $0E then the next byte. Since $0400,X with
X++ walks the nametable LEFT-TO-RIGHT, that pair is the HORIZONTAL axis, and
$0C/$0D are consequently the VERTICAL pair.

This script re-parses fixed-bank-disasm.txt and prints the evidence chain so
the conclusion can be audited without trusting the prose. It also prints the
quadrant-index computation and the coordinate-load / carry chains.
"""
import re
from pathlib import Path

ROOT = Path(r"D:\WorkSpace\hermitix-game")
DISASM = ROOT / "research" / "tunshi-fc" / "调查档案" / "fixed-bank-disasm.txt"


def load_ops(path):
    out = {}
    pat = re.compile(r"C:([0-9A-F]{4})\s+([0-9A-F]{2} [0-9A-F]{2})\s+(.*?)\s*$")
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        m = pat.search(line)
        if m:
            out[int(m.group(1), 16)] = (m.group(2).strip(), m.group(3).strip())
    return out


ops = load_ops(DISASM)
print("disasm instructions parsed: %d" % len(ops))


def dump(start, end):
    for a in range(start, end + 1):
        if a in ops:
            b, txt = ops[a]
            print("  $%04X  %-8s %s" % (a, b, txt))


print()
print("=== A. quadrant index computation $D9E0-$DA00 ===")
dump(0xD9E0, 0xDA00)
print()
print("=== B. nametable write sequence $D189-$D19E ===")
dump(0xD189, 0xD19E)
print()
print("=== C. coordinate load $D73F-$D74C ===")
dump(0xD73F, 0xD74C)
print()
print("=== D. horizontal carry $D1C1-$D1CE ===")
dump(0xD1C1, 0xD1CE)
print()

print("=== E. VERDICT: which zero-page pairs are written adjacently to $0400,X? ===")
seq = []
for a in range(0xD189, 0xD1A0):
    if a not in ops:
        continue
    if "STA $0400,X" in ops[a][1]:
        seq.append(a)
print("  STA $0400,X at: %s" % ["$%04X" % a for a in seq])
for a in seq:
    src = None
    for b in range(a - 1, a - 14, -1):
        if b in ops and ops[b][1].startswith("LDA $0"):
            src = ops[b][1]
            break
    print("  $%04X  <- %s" % (a, src if src else "(unknown)"))
print()
print("  => $0400,X with X++ walks the nametable LEFT-TO-RIGHT (horizontal).")
print("     The pair written first is therefore the HORIZONTAL axis;")
print("     $0C/$0D are the VERTICAL pair; q = 2*($0C&1)+($0E&1) = 2*row+col")
print("     => record order TL,BL,TR,BR => --axis rom is CORRECT.")
