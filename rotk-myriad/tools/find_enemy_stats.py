# -*- coding: utf-8 -*-
# 在 prg.bin 中搜索纪灵/袁术敌方固定数值模式，验证 ffsky 数值表是否对应本 ROM。只读。
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()

def find(pat, name, limit=8):
    hits = []
    i = prg.find(pat)
    while i != -1 and len(hits) < limit:
        hits.append(i)
        i = prg.find(pat, i + 1)
    print(name, [hex(h) for h in hits])
    for h in hits[:4]:
        lo = max(0, h - 8)
        print("   ctx@", hex(h), ":", " ".join("%02X" % b for b in prg[lo:h+22]))
    return hits

find(bytes([155, 70]), "纪灵 武力155/智70")
find(bytes([190, 135]), "袁术 武力190/智135")
find(bytes([0x0E, 0x01]), "兵力270 LE")
find(bytes([0x90, 0x01]), "兵力400 LE")
find(bytes([155, 70, 100, 0x0E, 0x01, 20, 15]), "纪灵 3stat+hp2LE+atk+def")
find(bytes([190, 135, 115, 0x90, 0x01, 20, 20]), "袁术 3stat+hp2LE+atk+def")
find(bytes([155, 70, 100, 0x0E, 0x01]), "纪灵 3stat+hp2LE")
find(bytes([190, 135, 115, 0x90, 0x01]), "袁术 3stat+hp2LE")
find(bytes([155, 70, 100, 0x0E, 0x01, 20, 15, 190, 135, 115]), "纪灵+袁术 相邻7B+3B")
find(bytes([20, 15]), "atk20/def15 邻对")
