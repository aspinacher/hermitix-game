# -*- coding: utf-8 -*-
"""统计 msg1-8 全文本中 char_map 缺失的字形索引及上下文。只读分析。"""
import json, os, re, glob

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}

tok_re = re.compile(r"\[E([0-9A-Fa-f])([0-9A-Fa-f]{2})=([0-9A-Fa-f]{2,3})\]")
sgl_re = re.compile(r"\[([0-9A-Fa-f]{2})\]")

missing = {}   # idx -> [(file, context)]
mapped = 0
for path in sorted(glob.glob(os.path.join(ROOT, "extracted", "msg*_struct.txt"))):
    name = os.path.basename(path)
    for lineno, line in enumerate(open(path, encoding="utf-8"), 1):
        # 上下文：把行内 token 换成已知字/■
        disp = line
        def dbl(m):
            global mapped
            P = int(m.group(1), 16); L = int(m.group(2), 16)
            idx = (P << 8) | L
            ch = cm.get(idx)
            if ch: mapped += 1; return ch
            missing.setdefault(idx, []).append((name, lineno))
            return "■"
        disp = tok_re.sub(dbl, disp)
        def sgl(m):
            v = int(m.group(1), 16)
            ch = cm.get(v)
            if ch and v < 0x80: return ch
            if ch: return ch
            return "·" if v >= 0xF0 else "?"
        disp = sgl_re.sub(sgl, disp)
        # 把 |C:xx| |xx| 控制标记清掉，压缩空白
        disp = re.sub(r"\|C:[0-9A-Fa-f]{2}\||\|[0-9A-Fa-f]{2}\|", "", disp)
        disp = disp.strip()
        if "■" in disp:
            for idx in [i for i, occ in missing.items() if any(o[0]==name and o[1]==lineno for o in occ)]:
                missing[idx].append((name, lineno, disp[:110]))

print("mapped double-byte tokens:", mapped)
print("missing distinct indices:", len(missing))
for idx in sorted(missing):
    occ = missing[idx]
    ctx = next((c for c in occ if len(c) > 2), None)
    print(hex(idx), "occurs", len(occ), "ctx:", (ctx[2] if ctx else ""))
