# -*- coding: utf-8 -*-
# 按正确字段序搜索敌方条目：byte2=智 byte3=武 byte4=速 byte6..7=兵力直存(LE)。只读。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
cm.update(ext)
def find_all(pat, limit=10):
    hits, i = [], prg.find(pat)
    while i != -1 and len(hits) < limit:
        hits.append(i); i = prg.find(pat, i + 1)
    return hits
pats = {
  "jiling(智70武155速100 hp270)": bytes([0x46, 0x9B, 0x64, 0x0E, 0x01]),
  "yuanshu(智135武190速115 hp400)": bytes([0x87, 0xBE, 0x73, 0x90, 0x01]),
  "yuanyin(智165武60 hp320)": bytes([0xA5, 0x3C, 0x40, 0x01]),
  "zhoucang(hp550)": bytes([0x26, 0x02]),
}
for name, pat in pats.items():
    hits = find_all(pat)
    print(name, "->", [hex(h) for h in hits])
    for h in hits[:3]:
        lo = max(0, h - 4)
        print("   ctx@", hex(h), ":", " ".join("%02X" % x for x in prg[lo:h+40]))