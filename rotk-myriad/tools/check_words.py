# -*- coding: utf-8 -*-
"""检查一批词在 char_map 中的覆盖情况。只读。"""
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)

words = ["狀態", "存檔", "讀檔", "結束", "返回", "隊伍", "士氣", "軍力", "攻擊", "計策",
         "防禦", "逃跑", "傷害", "劉備", "關羽", "張飛", "朱靈", "路昭", "紀靈", "袁術",
         "袁術軍", "山賊", "新野城", "荊州城", "襄陽城", "樊城", "博望坡", "戰鬥勝利",
         "獲得", "經驗", "倒下", "全滅", "施放", "成功撤退", "採取", "姿態", "造成",
         "反擊", "行動", "指令", "選擇", "兵力", "武力", "智力", "等級", "經驗值"]
for w in words:
    miss = [ch for ch in w if ch not in inv]
    print(("OK  " if not miss else "MISS") + " " + w + ("" if not miss else "  缺:" + ",".join(miss)))
