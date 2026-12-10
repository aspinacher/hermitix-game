# -*- coding: utf-8 -*-
# 并表：字形验证结果 + 武将条目姓名字段权威索引 → char_map_ext.json。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
p = os.path.join(ROOT, "game", "assets", "char_map_ext.json")
ext = json.load(open(p, encoding='utf-8'))
# 1) 字形匹配修正（ext27_anchor.json 判定）
fix = { "431": "列", "367": "胜", "831": "诩", "959": "尘", "975": "宵" }
# 2) 武将条目姓名字段权威索引（交叉验证：梁紀第二字0x2C8=紀靈第一字；袁術(E1 8C)→652=術 与 char_map 一致）
names = { "155": "其", "712": "紀", "565": "靈", "2128": "梁", "641": "剛", "2127": "勳", "781": "胤", "1632": "樂", "424": "就" }
for k, v in {**fix, **names}.items():
    old = ext.get(k)
    print(k, ":", old, "->", v)
    ext[k] = v
ext["_meta"] = {
  "description": "复刻版新增字形扩展映射（补 char_map.json 缺口）。来源：①语料语境推断 ②font-complete 字形匹配验证（top1 48%/top3 60.8%，250 样本盲测）③武将条目姓名字段权威索引（交叉验证）",
  "note": "缺口规律：双字节索引低半字节=F 的位置是复刻版新增字形区。简体干扰确认：新增字形含简体（胜/诩/尘），以字形为准。语境冲突保留项：655自/687國/703氣/719該/863言/879迎/911者（语境强、匹配器弱，标注 uncertainty）",
  "verified": "2026-12-11 font-complete + 姓名字段交叉验证",
  "uncertain": ["655", "687", "703", "719", "863", "879", "911"]
}
json.dump(ext, open(p, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print("merged, total:", len(ext) - 1)