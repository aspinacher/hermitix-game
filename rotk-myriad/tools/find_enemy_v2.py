# -*- coding: utf-8 -*-
# 用 Kongming 头部布局搜敌将：[reg][spr][智][武][速][敌兵]...。纪灵=智70/武155/速100；袁术=智135/武190/速115。只读。
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
def find_all(pat, limit=10):
    hits, i = [], prg.find(pat)
    while i != -1 and len(hits) < limit:
        hits.append(i); i = prg.find(pat, i + 1)
    return hits
pats = {
  "jiling 智70武155": bytes([0x46, 0x9B]),
  "yuanshu 智135武190": bytes([0x87, 0xBE]),
  "yuanyin 智165武60": bytes([0xA5, 0x3C]),
  "zhouxun 智35武120": bytes([0x23, 0x78]),
  "leijiu 智115武150": bytes([0x73, 0x96]),
}
for name, pat in pats.items():
    hits = find_all(pat)
    print(name, "->", [hex(h) for h in hits])
    for h in hits[:5]:
        lo = max(0, h - 3)
        print("   ctx@", hex(h), ":", " ".join("%02X" % x for x in prg[lo:h+34]))