# -*- coding: utf-8 -*-
# 从敌页提取 120 场剧情战斗编成表 → extracted/formations.json。只读。
import os, re, html as H, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
doc = open(os.path.join(ROOT, "tmp", "retrok_enemies.html"), encoding="utf-8", errors="replace").read()
t = re.sub(r"<script[\s\S]*?</script>|<style[\s\S]*?</style>", " ", doc)
t = re.sub(r"<t[rh][^>]*>", "\n", t)
t = re.sub(r"<td[^>]*>", "|", t)
t = re.sub(r"<[^>]+>", "", t)
t = H.unescape(t)
t = re.sub(r"[ \t\r]+", " ", t)
lines = [l.strip() for l in t.splitlines() if l.strip()]
rows = []
for l in lines:
    m = re.match(r"番号(\d+)\|敵(.+?)\|場所(.+?)\|地域(\d+|—)\|経験値(\d+)\|金(\d+)", l)
    if m:
        rows.append({
            "no": int(m.group(1)),
            "enemies": [x.strip() for x in m.group(2).split("・")],
            "place": m.group(3).strip(),
            "region": m.group(4),
            "exp": int(m.group(5)),
            "gold": int(m.group(6)),
        })
print("formations parsed:", len(rows))
for r in rows[:6]:
    print(r)
out = {
  "_meta": { "source": "retro-kouryakujo 敌页 話の中で起きる戦闘120件；敌名为日文原文，用传统名映射后使用；倍率推测=经验值列", "extracted": "2026-12-11" },
  "formations": rows,
}
json.dump(out, open(os.path.join(ROOT, "extracted", "formations.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved extracted/formations.json")