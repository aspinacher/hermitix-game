#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""glyph_anchor.py — 字形→汉字映射定案。

核心思路（不依赖目视判定、不依赖任何人的 READ 表）：
  分别在 frame buffer dump 中提取屏幕字形，反查到 ROM 中得到 5 个汉字的
  平面0 位图所在 PRG 偏移。把每个 32B（16x16 px, 1bpp, 4 瓦片）图案在全
  PRG(640KB) 内做精确模式匹配，得到该汉字在字形库中的所有出现位置。
  若 0x1D810 字形表中出现，则 (hit-0x1D810)/32 就是该字的**字形号**。
"""
import sys

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
PRG_BASE = 16  # iNES header
PRG_LEN = 640 * 1024

data = open(ROM, "rb").read()
assert len(data) == 655376, len(data)
PRG = data[PRG_BASE:PRG_BASE + PRG_LEN]
assert len(PRG) == PRG_LEN

# 5 个汉字：framebuffer dump → ROM 反查命中地址（PRG 内偏移）
ANCHORS = {
    "登": 0x84320,
    "记": 0x84340,
    "哪": 0x82A80,
    "个": 0x82A00,
    "录": 0x84720,
}


def all_occ(pat):
    out = []
    i = 0
    while True:
        j = PRG.find(pat, i)
        if j < 0:
            break
        out.append(j)
        i = j + 1
    return out


print("=" * 78)
print("STEP 1 — 5 个锚点汉字的 32B 位图在全 PRG 的精确匹配")
print("=" * 78)
anchor_rows = []
for hz, off in sorted(ANCHORS.items()):
    pat = PRG[off:off + 32]
    if len(pat) != 32:
        print(f"!! {hz} @0x{off:X} 读出越界")
        continue
    occ = all_occ(pat)
    print(f"\n{hz}  src=0x{off:05X}  bytes={pat[:8].hex()}..  hits={len(occ)}")
    for o in occ:
        rel = (o - 0x1D810) / 32
        tag = ""
        if abs(rel - round(rel)) < 1e-9 and 0 <= round(rel) < 256:
            tag = f"  <== 字形库A(glyph #{round(rel)})"
        print(f"    hit 0x{o:05X}   (hit-0x1D810)/32 = {rel:+.3f}{tag}")
    anchor_rows.append((hz, off, occ))

print()
print("=" * 78)
print("STEP 2 — 字形库 A（0x1D810 起 256x32B）各锚点命中情况汇总")
print("=" * 78)
glyph_of = {}
for hz, off, occ in anchor_rows:
    gids = [round((o - 0x1D810) / 32) for o in occ
            if abs((o - 0x1D810) / 32 - round((o - 0x1D810) / 32)) < 1e-9
            and 0 <= round((o - 0x1D810) / 32) < 256]
    print(f"  {hz}: 字形库A 中命中号 = {gids}")
    if len(gids) == 1:
        glyph_of[hz] = gids[0]
    elif len(gids) > 1:
        glyph_of[hz] = gids
print()
print("锚点字 → 字形号（唯一时）：", glyph_of)