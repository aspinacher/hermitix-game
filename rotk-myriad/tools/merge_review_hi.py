# -*- coding: utf-8 -*-
# 并入 review_hi 高分候选（8 个，主控位图逐格人工核验 ✓）。只改 char_map_ext.json。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
p = os.path.join(ROOT, "game", "assets", "char_map_ext.json")
ext = json.load(open(p, encoding='utf-8'))
add = { "217": "击", "351": "追", "543": "年", "1471": "吐", "1551": "靠", "1615": "担", "1903": "匡", "2159": "牛" }
for k, v in add.items():
    print(k, ":", ext.get(k), "->", v)
    ext[k] = v
ext["_meta"]["review_hi_merged"] = "2026-12-11 8 个 score>=0.95 候选经位图人工核验后并入（review_hi.md）"
json.dump(ext, open(p, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print("total:", len(ext) - 1)