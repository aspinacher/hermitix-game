# -*- coding: utf-8 -*-
# 提取战斗页全文文本。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "retrok_battle.html"), encoding="utf-8", errors="replace").read()
text = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
text = re.sub(r"<[^>]+>", "\n", text)
text = H.unescape(text)
lines = [l.strip() for l in text.splitlines() if l.strip()]
print("\n".join(lines[:90]))