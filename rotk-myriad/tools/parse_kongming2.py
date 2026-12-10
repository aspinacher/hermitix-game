# -*- coding: utf-8 -*-
# 提取 Kongming 页：1) Anatomy 字节布局段 2) 每武将 (地址, 十六进制, 名字) 读数。只读。
import os, re, html as H
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "kongming_officers.html"), encoding="utf-8", errors="replace").read()
text = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
text = re.sub(r"<[^>]+>", "|", text)
text = H.unescape(text)
text = re.sub(r"\|+", "|", text)
text = re.sub(r"[ \t\r]+", " ", text)
lines = [l.strip(" |") for l in text.splitlines() if l.strip(" |")]
# 1) Anatomy 段：找标题行，输出其后 60 行
for i, l in enumerate(lines):
    if "Anatomy of an Officer Entry" in l:
        print("=== ANATOMY @", i, "===")
        for x in lines[i:i+50]:
            print(x[:200])
        break
# 2) 每武将地址+hex+名字：匹配 0x06Exxx 地址行
addr_re = re.compile(r"0x06E[0-9A-Fa-f]{3}")
print()
print("=== per-officer rows (addr + name) ===")
count = 0
for i, l in enumerate(lines):
    m = addr_re.search(l)
    if m:
        seg = l[:180]
        if count < 40 or "Ji Ling" in l or "Yuan Shu" in l or "Zhu Ling" in l or "Lu Zhao" in l:
            print(seg)
        count += 1
print("total rows:", count)