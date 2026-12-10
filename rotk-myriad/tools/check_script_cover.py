# -*- coding: utf-8 -*-
# 校验 game/assets 各文本资源在合并字库后的覆盖情况。只读。
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
cm.update(ext)
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)

def check(name, text):
    miss = sorted({ch for ch in text if ch != "\n" and ch not in inv})
    print(("OK  " if not miss else "MISS") + " " + name + ("" if not miss else "  缺:" + ",".join(miss)))

sc = json.load(open(os.path.join(ROOT, "game", "assets", "chapter1_script.json"), encoding="utf-8"))
check("chapter1_script.raw 合计", "".join(s.get("raw", "") for s in sc["scenes"]))
for s in sc["scenes"]:
    check("  " + s["id"], s.get("raw", ""))
bd = json.load(open(os.path.join(ROOT, "game", "assets", "battle_data.json"), encoding="utf-8"))
texts = []
texts += bd["battle_commands"]
texts += list(bd["officers"].keys()) + list(bd["enemies"].keys())
texts += [bd["first_battle"]["story"]]
texts += [k + " 兵力" + str(v["hp"]) + " 武力" + str(v["atk"]) + " 防禦" + str(v["def"]) for k, v in bd["officers"].items()]
check("battle_data 渲染串", "".join(texts))
check("菜单串", "狀態存檔讀檔結束隊伍狀態兵力武力防禦Z/Enter 返回")
