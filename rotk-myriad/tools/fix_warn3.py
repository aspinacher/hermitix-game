# -*- coding: utf-8 -*-
# 119 行 CS8602 根因：TryGetValue 的 p 是 string?。改用 TryGetValue + 显式空检查。
import os, re
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "GameConfig.cs")
s = open(cp, encoding='utf-8').read()
new = "        if (_manifest.TryGetValue(id, out var p) && p is not null) return p;\n        return string.Empty;"
pat = re.compile(r"        return _manifest\.TryGetValue\(id, out var p\) \? p! : string\.Empty;")
s2 = pat.sub(new, s, count=1)
print("changed" if s2 != s else "NO-CHANGE")
open(cp, 'w', encoding='utf-8').write(s2)