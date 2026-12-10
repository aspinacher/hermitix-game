# -*- coding: utf-8 -*-
# 从 Kongming officers 页 HTML 提取字段布局说明（byte offset 相关段落）。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "kongming_officers.html"), encoding="utf-8", errors="replace").read()
text = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
text = re.sub(r"<[^>]+>", " ", text)
text = H.unescape(text)
text = re.sub(r"[ \t]+", " ", text)
lines = [l.strip() for l in text.splitlines() if l.strip()]
keep = []
for i, l in enumerate(lines):
    if re.search(r"byte|offset|0x0|intelligence|might|agility|HP|tactic|weapon|terrain|portrait|sprite|name|entry", l, re.I):
        keep.append(l[:300])
print(len(keep), "candidate lines")
for l in keep[:80]:
    print("-", l)