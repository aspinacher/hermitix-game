# -*- coding: utf-8 -*-
# 提取 retro-k party 页的武将一览表（235人）。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "retrok_party.html"), encoding="utf-8", errors="replace").read()
text = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
text = re.sub(r"<t[rh][^>]*>", "\n", text)
text = re.sub(r"<td[^>]*>", "|", text)
text = re.sub(r"<[^>]+>", "", text)
text = H.unescape(text)
text = re.sub(r"[ \t\r]+", " ", text)
lines = [l.strip() for l in text.splitlines() if l.strip()]
start = None
for i, l in enumerate(lines):
    if "武将一覧" in l:
        start = i
        break
print("table starts at line", start)
if start:
    for l in lines[start:start+80]:
        print(l[:220])