# -*- coding: utf-8 -*-
"""在 prg.bin 中搜索武将名单（单字节字形编码），定位可能的数值表。只读。"""
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
print("prg.bin size:", len(prg))

# 刘备关羽张飞 = A0 A1 / A2 A3 / A4 A5（每个名字可能带终止符或定长槽）
hits = []
for i in range(len(prg) - 6):
    if prg[i] == 0xA0 and prg[i+1] == 0xA1 and prg[i+2] == 0xA2 and prg[i+3] == 0xA3:
        hits.append(i)
print("A0A1A2A3 hits:", [hex(h) for h in hits])
for h in hits[:8]:
    lo = max(0, h - 16)
    ctx = prg[lo:h+48]
    print("--- @", hex(h), "---")
    print(" ".join("%02X" % b for b in ctx))

# 也搜 曹操袁绍 (BA BB BC BD) 连续
hits2 = []
for i in range(len(prg) - 4):
    if prg[i] == 0xBA and prg[i+1] == 0xBB and prg[i+2] == 0xBC and prg[i+3] == 0xBD:
        hits2.append(i)
print("BABBBCBD hits:", [hex(h) for h in hits2[:10]])
