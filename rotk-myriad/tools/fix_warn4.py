# -*- coding: utf-8 -*-
# CS8602 真因：_manifest 可空字典解引用（编译器无法跟踪 EnsureManifest 的保证）。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "GameConfig.cs")
s = open(cp, encoding='utf-8').read()
old = "        return _manifest.TryGetValue(id, out var p) ? (p ?? \"\") : \"\";"
new = "        return _manifest!.TryGetValue(id, out var p) ? (p ?? \"\") : \"\";"
print("changed" if old in s else "NO-CHANGE")
s = s.replace(old, new, 1)
open(cp, 'w', encoding='utf-8').write(s)