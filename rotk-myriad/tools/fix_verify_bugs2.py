# -*- coding: utf-8 -*-
# 3) project.godot stretch=disabled + 4) HUD 提示默认隐藏 F1 切换。
import os, re
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
# --- project.godot ---
pg = os.path.join(ROOT, "game", "project.godot")
s = open(pg, encoding='utf-8').read()
s = s.replace('window/stretch/mode="canvas_items"', 'window/stretch/mode="disabled"')
open(pg, 'w', encoding='utf-8').write(s)
print("stretch disabled:", 'window/stretch/mode="disabled"' in s)

# --- Chapter1Map: HUD 提示默认隐藏 + F1 切换 ---
p = os.path.join(ROOT, "game", "scripts", "Chapter1Map.cs")
s = open(p, encoding='utf-8').read()
if "_hintVisible" not in s:
    s = s.replace("    private Label? _hint;", "    private Label? _hint;\n    private bool _hintVisible; // 1:1 默认无 HUD；F1 切换（调试用）")
    s = s.replace("        UpdateHint();\n    }\n\n    public override void _Process", "        UpdateHint();\n        _hint!.Visible = _hintVisible;\n    }\n\n    public override void _Process")
    s = s.replace("        UpdateHint();\n    }", "        if (Input.IsKeyPressed(Key.F1) && _menuCooldown <= 0) { _hintVisible = !_hintVisible; _menuCooldown = 0.3; }\n        UpdateHint();\n        if (_hint is not null) _hint.Visible = _hintVisible;\n    }", 1)
    open(p, 'w', encoding='utf-8').write(s)
    print("hint gating done")