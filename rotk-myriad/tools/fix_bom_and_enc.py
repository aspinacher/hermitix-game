# -*- coding: utf-8 -*-
# 清理全部 config/assets JSON 的 BOM + 完成遇敌配置。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
def strip_bom(p):
    raw = open(p, 'rb').read()
    if raw[:3] == b'\xef\xbb\xbf':
        open(p, 'wb').write(raw[3:])
        return "BOM removed"
    return "clean"
for f in ["game_config.json", "ui_text.json", "map_config.json", "asset_manifest.json"]:
    print(f, "->", strip_bom(os.path.join(ROOT, "game", "config", f)))
for f in ["battle_data.json", "chapter1_script.json", "char_map.json", "char_map_ext.json", "text_all.json", "data/world_map_data.json"]:
    print(f, "->", strip_bom(os.path.join(ROOT, "game", "assets", f)))

# map_config 遇敌配置（BOM 清理后重读）
mp = os.path.join(ROOT, "game", "config", "map_config.json")
mc = json.load(open(mp, encoding='utf-8-sig'))
mc["encounters"] = {
  "enabled": True,
  "min_steps": 220,
  "var_steps": 180,
  "battle_keys": ["field_1", "field_2", "field_3"],
  "note": "步数阈值随机触发；原版遇敌率/区域表待 ROM 实证（formations.json 120 场已备）"
}
json.dump(mc, open(mp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print("encounters added")