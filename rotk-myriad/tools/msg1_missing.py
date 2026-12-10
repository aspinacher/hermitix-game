# -*- coding: utf-8 -*-
"""列出 msg1.json 中 ch 为空的字形索引及上下文。只读。"""
import json, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
toks = json.load(open(os.path.join(ROOT, "extracted", "msg1.json"), encoding="utf-8"))

def render(i, j):
    out = []
    for t in toks[i:j]:
        if t.get("t") == "char":
            out.append(t.get("ch") or ("<%X>" % t.get("idx", 0)))
        elif t.get("t") == "ctrl":
            v = t.get("v", 0)
            if v in (0xFB, 0x0A): out.append("\n")
            elif v in (0xFD, 0xF9, 0xF7, 0xF5, 0xF6, 0xF8, 0xFA): out.append("")
            else: out.append(chr(v) if 0x20 <= v < 0x7F else "")
        elif t.get("t") == "nl": out.append("\n")
    return "".join(out)

for i, t in enumerate(toks):
    if t.get("t") == "char" and not t.get("ch"):
        ctx = render(max(0, i-14), min(len(toks), i+15))
        print("idx=%d (0x%X)  ctx: %s" % (t["idx"], t["idx"], ctx.replace("\n", "⏎")))
