# -*- coding: utf-8 -*-
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)
words = ["漢獻帝", "旁白", "給", "予", "陣亡", "敵", "我軍", "全軍", "覆沒", "撤退", "勝利",
         "攻", "討伐", "抵抗", "受損", "全體", "迎戰", "出戰", "捐軀", "陷入", "苦戰",
         "士氣", "大增", "下", "回復", "態勢", " posture", "攻勢", "猛攻", "打擊", "受擊",
         "詔", "矯", "桃園", "結義", "加入", "隊伍", "否則", "更新", "裝備", "戰力", "提高"]
for w in words:
    miss = [ch for ch in w if ch not in inv]
    print(("OK  " if not miss else "MISS") + " " + w + ("" if not miss else "  缺:" + ",".join(miss)))
