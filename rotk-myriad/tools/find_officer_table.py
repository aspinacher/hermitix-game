# -*- coding: utf-8 -*-
# 用 Kongming 结构 + ffsky 数值锚定本项目 ROM 的武将表。只读。
# 结构：byte2=智力 byte3=武力 byte4=敏捷 byte6=兵力成长码(刘备8B/关羽8A/张飞84)
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()

def find_all(pat, limit=10):
    hits, i = [], prg.find(pat)
    while i != -1 and len(hits) < limit:
        hits.append(i); i = prg.find(pat, i + 1)
    return hits

pats = {
    "liu":  bytes([0xC8, 0x82, 0x55, 0x00, 0x8B]),
    "guan": bytes([0xB4, 0xF5, 0xA0, 0x00, 0x8A]),
    "zhang": bytes([0x3C, 0xFF, 0x78, 0x00, 0x84]),
    "liu_loose": bytes([0xC8, 0x82, 0x55]),
    "guan_loose": bytes([0xB4, 0xF5, 0xA0]),
}
found = {}
for name, pat in pats.items():
    hits = find_all(pat)
    print(name, "->", [hex(h) for h in hits])
    found[name] = hits

liu = found["liu"]; guan = found["guan"]; zhang = found["zhang"]
print("adjacency check:")
anchor = None
for a in liu:
    for b in guan:
        d = b - a
        if 0 < d < 0x80:
            print("  Liu %s -> Guan %s dist=%s" % (hex(a), hex(b), hex(d)))
            for c in zhang:
                d2 = c - b
                if 0 < d2 < 0x80:
                    print("    Guan %s -> Zhang %s dist=%s  <<< TRIPLE ANCHOR" % (hex(b), hex(c), hex(d2)))
                    anchor = a
for h in (liu + found["liu_loose"])[:4]:
    lo = max(0, h - 8)
    print("ctx", hex(h), ":", " ".join("%02X" % x for x in prg[lo:h+48]))
