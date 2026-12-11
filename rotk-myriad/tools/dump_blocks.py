# -*- coding: utf-8 -*-
# Dump 若干块的 64 tile 索引数组（列主序），看 $87(tile index) 的实际值域。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
def block(tb, bi):
    boff = tb * 0x2000 + bi * 72
    return prg[boff:boff + 72]
for tb, bi in [(4, 45), (4, 60), (4, 61), (38, 24), (24, 120)]:
    b = block(tb, bi)
    tiles = b[:64]
    attrs = b[64:72]
    uniq = sorted(set(tiles))
    print("bank %d block %d: tiles(min=%d max=%d uniq=%d) uniq_list=%s" % (
        tb, bi, min(tiles), max(tiles), len(uniq), [hex(x) for x in uniq[:20]]))
    print("   attrs:", " ".join("%02X" % a for a in attrs))
