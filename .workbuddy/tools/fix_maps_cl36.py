# -*- coding: utf-8 -*-
"""fix_maps_cl36.py — CL-36 地图数据落地：御座四切片族 + CB 条纹毯 + 城图房舍（一次性，已执行）。"""
import json
from pathlib import Path

MAPS = Path(__file__).resolve().parent.parent.parent / "rotk-myriad" / "data" / "maps"

# ---- xuzhou_palace.json ----
p = MAPS / "xuzhou_palace.json"
d = json.loads(p.read_text(encoding="utf-8"))
t = d["tiles"]
assert all(len(r) == 30 for r in t), "row length != 30"

# rows6-9 cols14-15: K -> 御座四切片 V/X/Y/Z（FC 御座 8C-9F@M8-11 cols14-15 = 引擎 rows6-9）
slices = {6: "V", 7: "X", 8: "Y", 9: "Z"}
for y, ch in slices.items():
    row = list(t[y])
    assert row[14] == row[15] == "K", f"row{y} cols14-15 not K: {row[14]}{row[15]}"
    row[14] = row[15] = ch
    t[y] = "".join(row)

# rows12-15 cols12-17: H -> J（CB 条纹毯；FC CB@M14-17 cols12-17）
for y in range(12, 16):
    row = list(t[y])
    assert all(row[x] == "H" for x in range(12, 18)), f"row{y} cols12-17 not all H"
    for x in range(12, 18):
        row[x] = "J"
    t[y] = "".join(row)

# 校验：行长 / 镜像对称 / 内容
assert all(len(r) == 30 for r in t)
for y in range(6, 10):
    assert t[y][14] == t[y][15], f"symmetry broken row{y}"
for y in range(12, 16):
    assert t[y][12:18] == "JJJJJJ", f"CB row{y} broken"
assert "H" not in "".join(t), "H still present"
p.write_text(json.dumps(d, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print("palace: rows6-9 cols14-15 =", [(t[y][14], t[y][15]) for y in range(6, 10)],
      "| rows12-15 cols12-17 = J x24 | H removed")

# ---- xuzhou.json ----
p2 = MAPS / "xuzhou.json"
d2 = json.loads(p2.read_text(encoding="utf-8"))
t2 = d2["tiles"]
n = sum(r.count("H") for r in t2)
t2 = [r.replace("H", "F") for r in t2]
d2["tiles"] = t2
assert all(len(r) == 24 for r in t2)
assert "H" not in "".join(t2)
p2.write_text(json.dumps(d2, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print("city: replaced", n, "H cells -> F")