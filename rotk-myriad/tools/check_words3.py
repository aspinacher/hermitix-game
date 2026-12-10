# -*- coding: utf-8 -*-
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
cm.update(ext)
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)
words = ["織蓆販履之徒拿命來吧", "紀靈", "袁術軍", "山賊", "戰鬥勝利", "獲得經驗值", "陣亡",
         "我軍全滅", "施放計策", "敵全體受損", "採取防禦", "成功撤退", "傷害", "兵力",
         "新野城", "博望坡", "荊州城", "襄陽城", "樊城", "這裏是", "攻", "計策", "防禦", "逃跑"]
for w in words:
    miss = [ch for ch in w if ch not in inv]
    print(("OK  " if not miss else "MISS") + " " + w + ("" if not miss else "  缺:" + ",".join(miss)))
