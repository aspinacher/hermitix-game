# -*- coding: utf-8 -*-
# 从 retro-kouryakujo party 页提取 16 种兵力成长型与经验表。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "retrok_party.html"), encoding="utf-8", errors="replace").read()
text = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
text = re.sub(r"<[^>]+>", "|", text)
text = H.unescape(text)
text = re.sub(r"\|+", "|", text)
text = re.sub(r"[ \t\r]+", " ", text)
lines = [l.strip(" |") for l in text.splitlines() if l.strip(" |")]
keep = []
for l in lines:
    if re.search(r"成長|兵力|タイプ|type|8B|8A|84|経験|レベル|LV", l):
        keep.append(l[:260])
print(len(keep), "lines")
for l in keep[:70]:
    print("-", l)