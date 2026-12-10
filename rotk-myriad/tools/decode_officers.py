# -*- coding: utf-8 -*-
# 按条目步长 0x1C 解码武将表 @0x6E0FA，输出智/武/速/兵力/姓名字形，匹配第一章武将。只读。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
cm.update(ext)
BASE = 0x6E0FA
STRIDE = 0x1C
N = 130
expect = { "劉備": (200,130,85), "關羽": (180,245,160), "張飛": (60,255,120), "紀靈": (70,155,100), "袁術": (135,190,115) }
print("idx | pal spr | 智 武 速 | b5 b6 b7 | names")
for i in range(N):
    off = BASE + i * STRIDE
    e = prg[off:off + STRIDE]
    pal, spr = e[0], e[1]
    zhi, wu, su = e[2], e[3], e[4]
    b5, b6, b7 = e[5], e[6], e[7]
    tail = e[16:STRIDE]
    glyphs, cur = [], []
    for b in tail:
        if b == 0xFF:
            if cur: glyphs.append(cur); cur = []
        elif 0x80 <= b <= 0xEF:
            cur.append(cm.get(b, "?" + format(b, "02X")))
    if cur: glyphs.append(cur)
    names = ["".join(g) for g in glyphs if g]
    mark = ""
    for nm, (ez, ew, es) in expect.items():
        if (zhi, wu, su) == (ez, ew, es):
            mark = "  <<< 匹配 " + nm
    print("%3d | %02X %02X | %3d %3d %3d | %02X %02X %02X | %s%s" % (i, pal, spr, zhi, wu, su, b5, b6, b7, " / ".join(names), mark))