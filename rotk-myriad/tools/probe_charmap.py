# -*- coding: utf-8 -*-
"""探查 char_map 中 <NNN> 标记的真实索引语义。只读。"""
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
keys = sorted(cm.keys())
print("key range:", hex(keys[0]), "->", hex(keys[-1]), "count:", len(keys))
lo = [k for k in keys if k < 0x100]
hi = [k for k in keys if k >= 0x100]
print("single-byte keys:", len(lo), "double-byte keys:", len(hi))
if hi:
    print("double-byte range:", hex(hi[0]), "->", hex(hi[-1]))
for cand in [0x25, 0x25F, 0x10, 0x10F, 0x2A, 0x2AF, 0x1AF, 0x18F, 0x2BF, 0x31F, 0x30F, 0x32F, 0x2CF]:
    print(hex(cand), "=", repr(cm.get(cand)))
# 兄 的索引反查
inv = {}
for k, v in cm.items():
    inv.setdefault(v, []).append(k)
for ch in ["兄", "成", "朝", "廷", "伍", "兵", "武", "備", "袁", "紹", "曹", "操"]:
    print(ch, "->", [hex(k) for k in inv.get(ch, [])])
