# -*- coding: utf-8 -*-
# 标题屏 1:1 修正：移除附加 PUSH START 提示（ROM 标题图自带文字；1:1 不加元素）。保留按键进游戏。
import os
cp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "scripts", "TitleScreen.cs")
s = open(cp, encoding='utf-8').read()
s = s.replace("        _hint = new Node2D { Position = new Vector2(88, 216) };\n        AddChild(_hint);\n        DrawHint();\n", "")
s = s.replace("    private void DrawHint()\n    {\n        if (_hint is null) return;\n        foreach (var c in _hint.GetChildren()) c.QueueFree();\n        if (!_blinkOn) return;\n        RomFont.DrawText(_hint, GameConfig.S(\"title.prompt\"), 0, 0, 1f, new Color(1, 1, 1), RomData.CharToIdx);\n    }\n\n", "")
s = s.replace("        if (_blink >= _blinkInterval) { _blink = 0; _blinkOn = !_blinkOn; DrawHint(); }\n\n", "")
open(cp, 'w', encoding='utf-8').write(s)
print("hint removed")