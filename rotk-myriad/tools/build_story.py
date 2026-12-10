# -*- coding: utf-8 -*-
"""从 msg1 解码文本中提取第一章剧情（开场→讨伐袁术→徐州），
生成 Godot 可用的 chapter1_story.json（结构化对话序列）。

第一章文本 = msg1 第 1~13 行（1-indexed）。
控制符说明：
  [A0]=刘备  [BA][BB]=曹操  [A2][A3]=关羽  [A4][A5]=张飞
  [FB]=逗号(汉字[FB]其实是"、"或句读)  [0D]=段落开始 [0A]=换行
  0xF9 + 2字节 = 选择分支标记
"""
import os, json, re
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
src = os.path.join(ROOT, "extracted", "msg1.json")   # token 化 JSON
out = os.path.join(ROOT, "game", "assets", "chapter1_story.json")

tokens = json.load(open(src, encoding="utf-8"))

# 先把 token 序列按换行/段落切成"行"（保持 token 结构）
lines = [[]]
for tok in tokens:
    if tok["t"] == "nl" or (tok["t"]=="ctrl" and tok.get("v")==0x0D):
        lines.append([])
    elif tok["t"] == "end":
        break
    else:
        lines[-1].append(tok)

print(f"msg1 切分出 {len(lines)} 行")

# 第一章 = 前 13 行
def line_text(line):
    return "".join(t.get("ch","") for t in line if t["t"]=="char")

for i, ln in enumerate(lines[:15]):
    print(f"  行{i+1}: {line_text(ln)[:60]}")

# 输出前 13 行 token 结构
story = {
    "title": "第一章 讨伐袁术",
    "range": "msg1 lines 1-13",
    "lines": lines[:13],
}
json.dump(story, open(out,"w",encoding="utf-8"), ensure_ascii=False)
print(f"\n已保存 {out}")
