# -*- coding: utf-8 -*-
"""扫描 extracted/msg*_struct.txt，输出缺口索引与上下文 JSON（含 in_ext 标记）。只读。"""
import json, os, re, glob, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext_raw = json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8"))
ext = {int(k): v for k, v in ext_raw.items() if k != "_meta"}
known = dict(cm)

# 1) cm 与 ext 索引重叠检查
overlap = sorted(set(cm) & set(ext))
for i in overlap:
    print("OVERLAP idx", i, "cm:", cm.get(i), "| ext:", ext.get(i))
print("overlap count:", len(overlap))

tok_re = re.compile(r"\[E([0-9A-Fa-f])([0-9A-Fa-f]{2})=([0-9A-Fa-f]{2,3})\]")
sgl_re = re.compile(r"\[([0-9A-Fa-f]{2})\]")
ctrl_re = re.compile(r"\|C:[0-9A-Fa-f]{2}\||\|[0-9A-Fa-f]{2}\|")

files = sorted(glob.glob(os.path.join(ROOT, "extracted", "msg*_struct.txt")))
print("struct files:", len(files))

missing = {}
total_tokens = 0
for path in files:
    name = os.path.basename(path)
    for lineno, line in enumerate(open(path, encoding="utf-8"), 1):
        line_idxs = []
        def dbl(m):
            P = int(m.group(1), 16); L = int(m.group(2), 16)
            idx = (P << 8) | L
            ch = known.get(idx)
            if ch: return ch
            line_idxs.append(idx)
            return "\u25a0"
        disp = tok_re.sub(dbl, line)
        def sgl(m):
            v = int(m.group(1), 16)
            ch = known.get(v)
            if ch: return ch
            return "\u00b7" if v >= 0xF0 else "?"
        disp = sgl_re.sub(sgl, disp)
        disp = ctrl_re.sub("", disp).strip()
        for idx in set(line_idxs):
            e = missing.setdefault(idx, {"count": 0, "files": {}, "contexts": [], "in_ext": idx in ext})
            e["count"] += 1
            e["files"][name] = e["files"].get(name, 0) + 1
            if len(e["contexts"]) < 6:
                e["contexts"].append({"file": name, "line": lineno, "text": disp[:120]})
        total_tokens += len(line_idxs)

print("missing distinct indices (vs char_map only):", len(missing))
print("  of which in ext:", sum(1 for v in missing.values() if v["in_ext"]))
print("  of which NOT in ext (still uncovered):", sum(1 for v in missing.values() if not v["in_ext"]))
out = os.path.join(HERE, "corpus_missing.json")
json.dump(missing, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("written:", out)
# 打印未覆盖的语料缺口上下文（排除 ext 已有的）
for idx in sorted(missing):
    if not missing[idx]["in_ext"]:
        c = missing[idx]["contexts"][0]
        print(hex(idx), "x%d" % missing[idx]["count"], c["file"], "ctx:", c["text"].replace("\n", "\u23ce"))
