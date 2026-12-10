# -*- coding: utf-8 -*-
"""把 msg1_decoded.txt 的 [XX] / <NNN> 标记解析为汉字（char_map），输出干净文本。
只读分析工具：不改任何资源文件。"""
import json, os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8"))
CM = {int(k): v for k, v in cm.items()}

def resolve_line(line):
    out, i = [], 0
    while i < len(line):
        c = line[i]
        if c == "<":
            m = re.match(r"<([0-9A-Fa-f]+)F>", line[i:])
            if m:
                idx = int(m.group(1), 16)
                out.append(CM.get(idx, "?"))
                i += m.end(); continue
            out.append(c); i += 1
        elif c == "[":
            m = re.match(r"\[([0-9A-Fa-f]{2})\]", line[i:])
            if m:
                v = int(m.group(1), 16)
                out.append(CM.get(v, "·"))
                i += m.end(); continue
            out.append(c); i += 1
        else:
            out.append(c); i += 1
    return "".join(out)

path = os.path.join(ROOT, "extracted", "msg1_decoded.txt")
lines = open(path, encoding="utf-8").read().splitlines()
n = int(sys.argv[1]) if len(sys.argv) > 1 else 16
for k, ln in enumerate(lines[:n], 1):
    print(f"--- line {k} raw ---")
    print(ln)
    print(f"--- line {k} resolved ---")
    print(resolve_line(ln))
    print()
