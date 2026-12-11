# -*- coding: utf-8 -*-
# Chapter1Map 读档处大小写修正（ApplyLoadedSave 内残留小写引用）。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "Chapter1Map.cs")
s = open(cp, encoding='utf-8').read()
s = s.replace("d.battleWon", "d.BattleWon")
s = s.replace("d.battleStage", "d.BattleStage")
s = s.replace("d.playerX", "d.PlayerX")
s = s.replace("d.playerY", "d.PlayerY")
print("occurrences fixed:", s.count("d.BattleWon"), s.count("d.BattleStage"))
open(cp, 'w', encoding='utf-8').write(s)