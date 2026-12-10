# -*- coding: utf-8 -*-
"""生成人工复核材料 v2。只读。"""
import json, os, sys
import numpy as np
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
FENCE = chr(96) * 3
NL = chr(10)
cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
corpus = json.load(open(os.path.join(HERE, "corpus_missing.json"), encoding="utf-8"))
gm = json.load(open(os.path.join(HERE, "glyph_matches.json"), encoding="utf-8"))
img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
arr = (np.array(img.convert("L")) != 0)
NC = arr.shape[1] // 11
def cell_mask(idx):
    r, c = divmod(idx, NC)
    return arr[r*11:(r+1)*11, c*11:(c+1)*11]
def art(idx):
    return NL.join("".join("#" if v else "." for v in row) for row in cell_mask(idx))

nb = [int(k) for k, v in gm.items() if not v["blank"]]
cons = [i for i in nb if gm[str(i)].get("consensus")]
print("nonblank", len(nb), "consensus", len(cons))
dupcells = [(i, gm[str(i)]["dup"]) for i in nb if "dup" in gm[str(i)]]
print("dup>=0.85 cells:", dupcells)

fcorpus = sorted([int(k) for k in corpus if int(k) % 16 == 15])
print("F-region corpus gaps:", len(fcorpus), [hex(i) for i in fcorpus])
lines = ["# F 区语料缺口复核材料", ""]
for i in fcorpus:
    m = gm.get(str(i), {})
    lines.append("## idx %d (0x%X)  ext=%s  corpus_count=%s  ink=%s" % (i, i, ext.get(i, "-"), corpus[str(i)]["count"], m.get("ink")))
    for c in corpus[str(i)]["contexts"][:3]:
        lines.append("- ctx %s:%s %s" % (c["file"], c["line"], c["text"].replace(NL, "|NL|")))
    if "top" in m:
        lines.append("- top: %s" % json.dumps(m["top"], ensure_ascii=False))
        lines.append("- alt: %s" % json.dumps(m["alt"], ensure_ascii=False))
        lines.append("- consensus: %s  sys1: %s" % (m.get("consensus"), json.dumps({k: v[0] for k, v in m.get("sys", {}).items()}, ensure_ascii=False)))
    lines.append(FENCE)
    lines.append(art(i))
    lines.append(FENCE)
    lines.append("")
open(os.path.join(HERE, "review_F.md"), "w", encoding="utf-8").write(NL.join(lines))
print("saved review_F.md")

sc = json.load(open(os.path.join(ASSETS, "chapter1_script.json"), encoding="utf-8"))
bd = json.load(open(os.path.join(ASSETS, "battle_data.json"), encoding="utf-8"))
texts = []
for s in sc["scenes"]:
    texts.append(("chapter1:" + s["id"], s.get("raw", "")))
bt = bd.get("battles", {})
parts = []
for k, v in bt.items():
    parts.append(str(v.get("title", "")))
    for e in v.get("enemies", []):
        parts.append(str(e.get("name", "")))
texts.append(("battles", " ".join(parts)))
texts.append(("party", " ".join(str(p.get("name", "")) for p in bd.get("party", []))))
lines2 = ["# 19 个非语料 ext 字的使用语境", ""]
for i in sorted(ext):
    ch = ext[i]
    hits = []
    for name, t in texts:
        p = t.find(ch)
        while p >= 0 and len(hits) < 4:
            hits.append((name, t[max(0, p-12):p+13].replace(NL, "|NL|")))
            p = t.find(ch, p+1)
    m = gm.get(str(i), {})
    lines2.append("## %d (%s) hits=%d ink=%s" % (i, ch, len(hits), m.get("ink")))
    for name, ctx in hits:
        lines2.append("- %s: …%s…" % (name, ctx))
    if "top" in m:
        lines2.append("- glyph top: %s consensus=%s" % (json.dumps(m["top"], ensure_ascii=False), m.get("consensus")))
    lines2.append(FENCE)
    lines2.append(art(i))
    lines2.append(FENCE)
    lines2.append("")
open(os.path.join(HERE, "review_ext19.md"), "w", encoding="utf-8").write(NL.join(lines2))
print("saved review_ext19.md")

tierA = [i for i in cons if gm[str(i)]["top"][1] >= 0.90 and not (0x16 <= i <= 0x8F)]
hi = [i for i in nb if gm[str(i)]["top"][1] >= 0.95 and not (0x16 <= i <= 0x8F)]
print("TierA(consensus&>=0.90):", len(tierA), "score>=0.95:", len(hi))
json.dump({"tierA": tierA, "hi": hi}, open(os.path.join(HERE, "tierAB.json"), "w", encoding="utf-8"))
lines3 = ["# 高分候选（score>=0.95，非图形区）", ""]
for i in hi:
    m = gm[str(i)]
    lines3.append("- %d (0x%X) ink=%d top=%s alt=%s dup=%s corpus=%s consensus=%s" % (i, i, m["ink"], json.dumps(m["top"], ensure_ascii=False), json.dumps(m["alt"], ensure_ascii=False), json.dumps(m.get("dup")), "Y" if "corpus" in m else "N", m.get("consensus")))
    lines3.append(FENCE); lines3.append(art(i)); lines3.append(FENCE)
open(os.path.join(HERE, "review_hi.md"), "w", encoding="utf-8").write(NL.join(lines3))
print("saved review_hi.md")

lines4 = ["# 近重复格对照（dup>=0.85）", ""]
for i, dv in dupcells:
    j = dv["idx"]
    lines4.append("## idx %d (0x%X) vs covered %d (%s) iou=%.4f" % (i, i, j, dv["char"], dv["iou"]))
    lines4.append(FENCE); lines4.append(art(i)); lines4.append(FENCE)
    lines4.append(FENCE); lines4.append(art(j)); lines4.append(FENCE)
    lines4.append("")
open(os.path.join(HERE, "review_dup.md"), "w", encoding="utf-8").write(NL.join(lines4))
print("saved review_dup.md")