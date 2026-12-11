# -*- coding: utf-8 -*-
# Chapter1Map 增加 SpecialDialogFor 方法（幂等）。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "Chapter1Map.cs")
s = open(cp, encoding='utf-8').read()
if "private string? SpecialDialogFor" in s:
    print("method already added")
    raise SystemExit
anchor = "    private string EventRaw(string key)"
method = (
    "    private string? SpecialDialogFor(string place)\n",
    "    {\n",
    "        var sp = GameConfig.M(\"special_dialogs\");\n",
    "        foreach (var p in sp.EnumerateObject())\n",
    "            if (p.Name == place) return p.Value.GetString();\n",
    "        return null;\n",
    "    }\n\n",
    anchor,
)
assert anchor in s, "anchor missing"
s = s.replace(anchor, "".join(method), 1)
open(cp, 'w', encoding='utf-8').write(s)
print("method added")