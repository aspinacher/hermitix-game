# -*- coding: utf-8 -*-
# 修剩余 CS8602（119 行 p 空引用警告）。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "GameConfig.cs")
s = open(cp, encoding='utf-8').read()
old = "? p : \"\";"
new = "? p! : \"\";"
s = s.replace(old, new, 1)
open(cp, 'w', encoding='utf-8').write(s)
print("fixed")