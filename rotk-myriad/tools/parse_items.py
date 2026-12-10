# -*- coding: utf-8 -*-
# 提取武器威力表（装備と道具页）。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "retrok_items.html"), encoding="utf-8", errors="replace").read()
t = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
t = re.sub(r"<t[rh][^>]*>", "\n", t)
t = re.sub(r"<td[^>]*>", "|", t)
t = re.sub(r"<[^>]+>", "", t)
t = H.unescape(t)
t = re.sub(r"[ \t\r]+", " ", t)
lines = [l.strip() for l in t.splitlines() if l.strip()]
for l in lines:
    if re.search(r"つるぎ|かたな|やり|おの|ゆみ|威力|武器", l) and re.search(r"[0-9]", l):
        print(l[:200])