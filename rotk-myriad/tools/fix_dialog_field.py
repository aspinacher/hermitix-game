# -*- coding: utf-8 -*-
# Chapter1Map 补漏字段 _dialogOpen。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "Chapter1Map.cs")
s = open(cp, encoding='utf-8').read()
if "private bool _dialogOpen" in s:
    print("field exists")
    raise SystemExit
anchor = "    private Node2D? _dialogSprites;"
assert anchor in s, "anchor missing"
s = s.replace(anchor, anchor + "\n    private bool _dialogOpen;", 1)
open(cp, 'w', encoding='utf-8').write(s)
print("field added")