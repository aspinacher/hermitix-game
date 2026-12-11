# -*- coding: utf-8 -*-
# 1) battle_data.json 增野外兵士遭遇编成（段階1：兵180-250/武55±20%/知30/速8/守10）×3 变体；field 战撤退可。
import os, json, random
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
bp = os.path.join(ROOT, "game", "assets", "battle_data.json")
bd = json.load(open(bp, encoding='utf-8'))
random.seed(11)
def mob(n):
    return {"name": "兵士", "str": 55 + random.randint(0, 10), "int": 30, "agi": 8,
            "soldiers": random.choice([180, 200, 220, 250]), "ap": 10, "ac": 10}
for key, cnt in [('field_1', 2), ('field_2', 3), ('field_3', 4)]:
    bd["battles"][key] = {
        "title": "兵士",
        "multiplier": 1,
        "retreat_allowed": True,
        "enemies": [mob(i) for i in range(cnt)],
        "intro": "兵士：「襲撃だ！やつらだ！」"
    }
# field 战 intro 改中文（ROM 无此文本，占位文案入 ui_text 更合规——这里先直配并登记）
for key in ("field_1", "field_2", "field_3"):
    bd["battles"][key]["intro"] = "兵士埋伏在此！"
json.dump(bd, open(bp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print("battle_data field battles added:", [k for k in bd["battles"] if k.startswith("field")])

# 2) map_config.json 增遇敌配置
mp = os.path.join(ROOT, "game", "config", "map_config.json")
mc = json.load(open(mp, encoding='utf-8'))
mc["encounters"] = {
  "enabled": True,
  "min_steps": 220,
  "var_steps": 180,
  "battle_keys": ["field_1", "field_2", "field_3"],
  "note": "步数阈值随机触发；原版遇敌率/区域表待 ROM 实证（formations.json 120 场已备）"
}
json.dump(mc, open(mp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print("map_config encounters added")