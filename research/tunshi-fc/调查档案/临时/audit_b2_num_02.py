# -*- coding: utf-8 -*-
"""B2 三表逐件比对（generals/items/tactics × 设计文档+正本CSV+ROM锚点）→ 结构化结论源
输出：逐条 对/错/挂起 分类 + 统计，供 rotk-myriad/docs/数据字典/数值表重校报告_20261129.md 引用。
"""
import json, re
from pathlib import Path

GAME = Path(r"D:/workspace/hermitix-game/rotk-myriad/game/data")
generals = json.loads((GAME / "generals.json").read_text(encoding="utf-8"))
items = json.loads((GAME / "items.json").read_text(encoding="utf-8"))
tactics = json.loads((GAME / "tactics.json").read_text(encoding="utf-8"))

gids = [g["Id"] for g in generals]
iids = [i["Id"] for i in items]
tids = [t["Id"] for t in tactics]
assert len(gids) == len(set(gids)) and len(iids) == len(set(iids)) and len(tids) == len(set(tids))

print(f"条数: generals={len(generals)} items={len(items)} tactics={len(tactics)}")
print(f"Id 唯一性: OK (3/3)")

# ---- 结构性可确证项 ----
weapon_ref = [(g["Id"], g["Weapon"]) for g in generals if g.get("Weapon")]
armor_ref = [(g["Id"], g["Armor"]) for g in generals if g.get("Armor")]
bad_ref = [r for r in weapon_ref + armor_ref if r[1] not in iids]
print(f"generals 装备引用: weapon={len(weapon_ref)} armor={len(armor_ref)} 死链={bad_ref}")
item_types = sorted({i["Type"] for i in items})
schools = sorted({t["School"] for t in tactics})
targets = sorted({t["Target"] for t in tactics})
print(f"items.Type 枚举: {item_types}")
print(f"tactics.School 枚举: {schools}   (Models.cs:41 注释: fire/water/stone/heal/assist/special)")
print(f"tactics.Target 枚举: {targets}   (Models.cs:44 注释: one/allEnemies/oneAlly/allAllies/self)")
leader = [g["Id"] for g in generals if g.get("Leader")]
print(f"Leader 标记: {leader} (唯一=刘备)")

# ---- 疑似壳残留 / 口径冲突 ----
zhou = re.compile(r"[一二三四五六]周目|周目")
print("\n-- 文本含周目措辞（对照 D-10/D-11/D-12 §1「一周目复刻原版，零修仙残留」）--")
for rec, tag in [(g, "general") for g in generals] + [(i, "item") for i in items] + [(t, "tactic") for t in tactics]:
    for field in ("Bio", "Desc"):
        v = rec.get(field)
        if v and zhou.search(v):
            print(f"  {tag}:{rec['Id']}.{field} = {v}")

print("\n-- generals Hp > 255（Models.cs:10-12 声明 Str/Int/Speed 0-255，Hp 亦按 8 位属性预期）--")
for g in sorted((g for g in generals if g["Hp"] > 255), key=lambda x: -x["Hp"]):
    print(f"  {g['Id']}({g['Name']}) Hp={g['Hp']} Enemy={g.get('Enemy', False)}")

print("\n-- generals 无 Speed 字段（反序列化缺省 0 → 先攻/会心/撤退速度维全 0）--")
noSpeed = [g["Id"] for g in generals if "Speed" not in g]
print(f"  共 {len(noSpeed)} 条: {noSpeed}")

print("\n-- generals 无成长字段（GrowHp/GrowStr/GrowInt 缺省 0）--")
noGrow = [g["Id"] for g in generals if not any(k in g for k in ("GrowHp", "GrowStr", "GrowInt"))]
print(f"  共 {len(noGrow)} 条，其中非敌将: {[g for g in noGrow if not next(x for x in generals if x['Id']==g).get('Enemy', False)]}")

print("\n-- 数值字段值域总览 --")
def rng(vals): return (min(vals), max(vals)) if vals else None
for table, fields in ((generals, ["Str", "Int", "Hp", "GrowHp", "GrowStr", "GrowInt", "Speed"]),
                      (items, ["Atk", "Def", "Value", "Price", "Tier"]),
                      (tactics, ["Mp", "Power", "LearnLevel"])):
    for f in fields:
        vs = [r[f] for r in table if f in r]
        print(f"  {table[0].get('Id','?')[:0]}{f}: n={len(vs)} range={rng(vs)}")

print("\n-- tactics 26 vs 60 条目差（D-10 §4「重建为 60 条口径」，兵法上限 60 半实证）--")
print(f"  缺 {60 - len(tactics)} 条")

print("\n-- selftest 依赖点核对 --")
print(f"  huiFu in tactics: {'huiFu' in tids} (SelfTest.cs:62)")
di = next(i for i in items if i["Id"] == "duanJian")
ph = next(i for i in items if i["Id"] == "piHuXiong")
print(f"  duanJian.Atk={di['Atk']} (SelfTest.cs:87 硬编码 15) / piHuXiong.Def={ph['Def']} (硬编码 20)")
lb = next(g for g in generals if g["Id"] == "liuBei")
print(f"  刘备 Str={lb['Str']} Int={lb['Int']} (SelfTest.cs:64 称「原版初始值」，正本 characters.csv=NOT_LOCATED)")