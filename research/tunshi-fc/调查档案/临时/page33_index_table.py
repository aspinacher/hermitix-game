#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""page33_index_table.py — 页0x33 字形索引表解码（定案版）。

真相位 = PRG 0x67BFA（bank 0x34 页内偏移 0x1BFA）。
组步长 = 7B = 6 字形号 + 1 段分隔符。
组数 93（界：分隔符续 {$00,$10,$20,$80,$90} 中断于 0x67E85=0x6D）。

反汇编引用链（固定 bank）：$C112 LDY $4D / TYA / AND #$7F / TAY /
  LDA $8100,Y->$F3 / LDA $8180,Y->$F4 / LDY #$02 / LDA ($F3),Y / CMP #$FF / BEQ / INY / BNE

输出：数据表/文本/page33-index-table.csv
"""
import csv
import os

BASE = r"D:/workspace/hermitix-game/research/tunshi-fc"
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = os.path.join(BASE, "数据表", "文本", "page33-index-table.csv")

PRG_FILE = 0x67BFA          # 真相位
VALID_SEPS = {0x00, 0x10, 0x20, 0x80, 0x90}
GROUP = 7

rom = open(ROM, "rb").read()
PRG = rom[16:16 + 640 * 1024]


def parse():
    n = 0
    while PRG[PRG_FILE + n * GROUP + 6] in VALID_SEPS:
        n += 1
    return n


def classify(six):
    s = sorted(six)
    if s == list(range(s[0], s[0] + 6)):
        pat = tuple(v - six[0] for v in six)
        if pat == (0, 1, 2, 3, 4, 5):
            return "identity"
        if pat == (0, 1, 4, 5, 2, 3):
            return "pair3-cross(a,a+1|a+4,a+5|a+2,a+3)"
        return "perm:%s" % (pat,)
    return "non-contiguous"


def main():
    n = parse()
    rows = []
    for k in range(n):
        off = PRG_FILE + k * GROUP
        six = list(PRG[off:off + 6])
        sep = PRG[off + 6]
        rows.append({
            "group_no": k,
            "prg_offset_hex": "0x%05X" % off,
            "cpu_window_addr_hex": "0x%04X" % (0x8000 + (off - 0x34 * 0x2000)),
            "glyph_id_hex": " ".join("%02X" % v for v in six),
            "glyph_id_dec": " ".join(str(v) for v in six),
            "sep_hex": "%02X" % sep,
            "pattern": classify(six),
        })
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)

    # 摘要
    import collections
    cnt = collections.Counter()
    for r in rows:
        cnt.update(int(v, 16) for v in r["glyph_id_hex"].split())
    print("groups          :", n)
    print("table range     : 0x%05X - 0x%05X" % (PRG_FILE, PRG_FILE + n * GROUP - 1))
    print("entries         :", n * 6)
    print("glyph coverage  : %d / 256 (missing: %s)" % (
        len(cnt), sorted(set(range(256)) - set(cnt))))
    print("multiplicity    :", dict(collections.Counter(cnt.values())))
    print("gap check       : %s" % ("NO GAPS" if sorted(cnt) == list(range(256)) or
                                     sorted(cnt) == list(range(1, 256)) else "gaps!"))
    print("-> ", OUT)


if __name__ == "__main__":
    main()