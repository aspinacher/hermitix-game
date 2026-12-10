# -*- coding: utf-8 -*-
# 校验 msg1 L17/L18 拟用文本的覆盖（含 ext）。只读。
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
ext[153] = "心"  # 拟新增：小[99]心 / [99]思慎密 两处语境互证
cm.update(ext)
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)

l17 = "朱靈\n「玄德公，現在偽帝袁術\n　已敗，吾等也不必逗留\n早回都城\n　向丞相繳令\n朱靈，露昭回城去了"
l18a = "陳登\n「劉使君，徐州太守車冑\n　奉曹操之命，要加害於你"
l18b = "請你多加小心！"
menu_extra = "戰後"
for name, t in [("L17战后", l17), ("L18陳登a", l18a), ("L18陳登b", l18b), ("menu_extra", menu_extra)]:
    miss = sorted({ch for ch in t if ch != "\n" and ch not in inv})
    print(("OK  " if not miss else "MISS") + " " + name + ("" if not miss else "  缺:" + ",".join(miss)))
