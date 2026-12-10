# -*- coding: utf-8 -*-
# 提取敌页（杂兵/武将守备值）与武器页（武器威力）。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
def to_lines(p):
    doc = open(os.path.join(ROOT, "tmp", p), encoding="utf-8", errors="replace").read()
    t = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
    t = re.sub(r"<t[rh][^>]*>", "\n", t)
    t = re.sub(r"<td[^>]*>", "|", t)
    t = re.sub(r"<[^>]+>", "", t)
    t = H.unescape(t)
    t = re.sub(r"[ \t\r]+", " ", t)
    return [l.strip() for l in t.splitlines() if l.strip()]
print("=== ENEMIES: 兵士/盗賊/袁術軍 相关行 ===")
for l in to_lines("retrok_enemies.html"):
    if re.search(r"兵士|盗賊|袁術|紀霊|守り|HP| 이름", l):
        print(l[:200])