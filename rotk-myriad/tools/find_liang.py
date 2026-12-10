# -*- coding: utf-8 -*-
# 从敌方武将条目提取姓名字形索引（ROM 权威）。梁剛=智45武85；梁紀=智90武105。只读。
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
region = prg[0x6E2F0:0x6E460]
for name, pat in {
  "梁剛": bytes([0x2D, 0x55]),
  "梁紀": bytes([0x5A, 0x69]),
}.items():
    i = region.find(pat)
    while i != -1:
        off = 0x6E2F0 + i - 2
        e = prg[off:off+40]
        print(name, "entry@", hex(off), ":", " ".join("%02X" % b for b in e))
        i = region.find(pat, i + 1)