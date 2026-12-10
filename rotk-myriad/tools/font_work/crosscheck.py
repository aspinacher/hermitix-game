# -*- coding: utf-8 -*-
"""交叉检查：ext 索引与语料缺口的关系；chapter1_script/battle_data 当前覆盖基线。只读。"""
import json, os, sys, re, glob

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext_raw = json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8"))
ext = {int(k): v for k, v in ext_raw.items() if k != "_meta"}
missing = json.load(open(os.path.join(HERE, "corpus_missing.json"), encoding="utf-8"))

mset = set(int(k) for k in missing)
print("ext in corpus-missing:", sorted(i for i in ext if i in mset))
print("ext NOT in corpus-missing:", sorted(i for i in ext if i not in mset))
print("corpus-missing in ext (chars):", [(hex(i), ext[i]) for i in sorted(mset & set(ext))])
print("corpus-missing F-nibble count:", sum(1 for i in mset if i % 16 == 15))
print("corpus-missing non-F count:", sum(1 for i in mset if i % 16 != 15))
print("non-F corpus-missing idx:", [hex(i) for i in sorted(mset) if i % 16 != 15])

# chapter1_script / battle_data 当前覆盖基线
inv = {}
for k, v in cm.items(): inv.setdefault(v, set()).add(k)
def inv_add(d):
    for k, v in d.items(): inv.setdefault(v, set()).add(k)
inv_add(ext)

sc = json.load(open(os.path.join(ASSETS, "chapter1_script.json"), encoding="utf-8"))
text1 = "".join(s.get("raw", "") for s in sc["scenes"])
miss1 = sorted({ch for ch in text1 if ch != "\n" and ch not in inv})
print("chapter1_script missing chars:", miss1)

bd = json.load(open(os.path.join(ASSETS, "battle_data.json"), encoding="utf-8"))
texts = []
texts += bd["battle_commands"]
texts += list(bd["officers"].keys()) + list(bd["enemies"].keys())
texts += [bd["first_battle"]["story"]]
texts += [k + " 兵力" + str(v["hp"]) + " 武力" + str(v["atk"]) + " 防禦" + str(v["def"]) for k, v in bd["officers"].items()]
text2 = "".join(texts)
miss2 = sorted({ch for ch in text2 if ch != "\n" and ch not in inv})
print("battle_data missing chars:", miss2)

menu = "狀態存檔讀檔結束隊伍狀態兵力武力防禦Z/Enter 返回"
miss3 = sorted({ch for ch in menu if ch != "\n" and ch not in inv})
print("menu missing chars:", miss3)

# chapter1_script 中每个 scene 的前 60 字预览
for s in sc["scenes"][:6]:
    print("scene", s["id"], "raw[:60]:", s.get("raw", "")[:60].replace("\n", "\u23ce"))
