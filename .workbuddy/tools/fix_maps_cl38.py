# -*- coding: utf-8 -*-
"""fix_maps_cl38.py — CL-38 御座实证直搬落地：tiles.json 字符置换 + 宫殿地图八分改写（一次性，已执行）。"""
import json
from pathlib import Path

MAPS = Path(__file__).resolve().parent.parent.parent / "rotk-myriad" / "data" / "maps"
TILES = Path(__file__).resolve().parent.parent.parent / "rotk-myriad" / "data" / "assets" / "tiles.json"

# ============ 1) tiles.json：删 V/X/Y/Z（手绘四切片，被直搬八分取代） ============
d = json.loads(TILES.read_text(encoding="utf-8"))
rows = [r for r in d if isinstance(r, dict) and "tile" in r]
head = [r for r in d if not (isinstance(r, dict) and "tile" in r)]

drop = set("VXYZ")
rows = [r for r in rows if r["tile"] not in drop]
assert not any(r["tile"] in drop for r in rows), "V/X/Y/Z 未删净"

# 御座八分（FC 8C-9F@M8-11 cols14-15 逐格直搬；blocked=true 同前四切片）
throne8 = [
    ("A", "御座·华盖靠背顶·左半(FC直搬)", "throneTopL"),
    ("E", "御座·华盖靠背顶·右半(FC直搬)", "throneTopR"),
    ("I", "御座·靠背中段·左半(FC直搬)", "throneBackL"),
    ("L", "御座·靠背中段·右半(FC直搬)", "throneBackR"),
    ("M", "御座·扶手座面·左半(FC直搬)", "throneSeatL"),
    ("N", "御座·扶手座面·右半(FC直搬)", "throneSeatR"),
    ("O", "御座·座面基座·左半(FC直搬)", "throneBaseL"),
    ("Q", "御座·座面基座·右半(FC直搬)", "throneBaseR"),
]
for ch, name, path in throne8:
    if any(r["tile"] == ch for r in rows):
        continue                      # 幂等：已登记则跳过
    assert not any(r["tile"] == ch for r in rows), "字符 %s 已登记" % ch
    rows.append({"tile": ch, "name": name, "path": "assets/tiles/%s.png" % path, "blocked": True})
# J 条纹毯：贴图内容更换为 CB 直搬（路径不变）
for r in rows:
    if r["tile"] == "J":
        r["name"] = "御座前条纹毯(CB实证直搬)"

# 排序稳定化：按 tile 字符序（跳过非条目头注释）
rows.sort(key=lambda r: r["tile"])
out = head + rows
TILES.write_text(json.dumps(out, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
reg = {r["tile"] for r in rows}
print("tiles.json: %d 项，御座八分 %s 已登记；V/X/Y/Z 已删" % (len(rows), [c for c, _, _ in throne8]))

# ============ 2) xuzhou_palace.json：rows6-9 cols14-15 → 八分 ============
p = MAPS / "xuzhou_palace.json"
pm = json.loads(p.read_text(encoding="utf-8"))
t = pm["tiles"]
eight = {6: ("A", "E"), 7: ("I", "L"), 8: ("M", "N"), 9: ("O", "Q")}
for y, (lc, rc) in eight.items():
    row = list(t[y])
    assert row[14] == row[15], "row%d cols14-15 非对称" % y
    row[14], row[15] = lc, rc
    t[y] = "".join(row)
assert all(len(r) == 30 for r in t), "行长漂移"
for y in range(6, 10):
    assert t[y][14:16] == "".join(eight[y]), "row%d 八分写入失败" % y
p.write_text(json.dumps(pm, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print("xuzhou_palace: rows6-9 cols14-15 =", [t[y][14:16] for y in range(6, 10)])

# ============ 3) 全库校验：三图字符全部登记 ============
for m in ("world1", "xuzhou", "xuzhou_palace"):
    mm = json.loads((MAPS / (m + ".json")).read_text(encoding="utf-8"))
    used = {"".join(r) for r in mm["tiles"]}
    used = {c for s in used for c in s}
    un = sorted(used - reg)
    assert not un, "%s 未登记字符: %s" % (m, un)
    print("校验 %s: %d 字符全部登记" % (m, len(used)))
print("OK")