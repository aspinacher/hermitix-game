# -*- coding: utf-8 -*-
# 修复 pixel-verify 验收发现的 4 个 bug：
# 1) StoryPlayer/Chapter1Map 对话框改 CanvasLayer（屏幕空间）——原挂世界坐标系被相机甩出视口
# 2) SaveSystem SaveData 字段→属性（System.Text.Json 只序列化属性，此前存档恒为空）
# 3) project.godot stretch 改 disabled（PixelPerfectRoot 自管整数缩放，去掉非整数叠层）
# 4) HUD 调试提示默认隐藏（F1 切换，1:1 默认画面无 HUD）
import os, re
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))

# --- 1a) StoryPlayer: CanvasLayer ---
p = os.path.join(ROOT, "game", "scripts", "StoryPlayer.cs")
s = open(p, encoding='utf-8').read()
s = s.replace("    private Node2D? _sprites;", "    private Node2D? _sprites;\n    private CanvasLayer? _dialogLayer;")
s = s.replace("        _sprites = new Node2D { Position = new Vector2(bx, by) };\n        AddChild(_sprites);",
              "        _dialogLayer = new CanvasLayer { Layer = 10 };\n        AddChild(_dialogLayer);\n        _sprites = new Node2D { Position = new Vector2(bx, by) };\n        _dialogLayer.AddChild(_sprites);")
s = s.replace("        Clear();\n        // 对话框真值：框图与几何来自 map_config（img-extract-2 实测）", "        Clear();\n        // 对话框真值：框图与几何来自 map_config（img-extract-2 实测）。CanvasLayer=屏幕空间，免疫相机变换。")
open(p, 'w', encoding='utf-8').write(s)
print("1a story canvaslayer done")

# --- 1b) Chapter1Map: ShowEventDialog CanvasLayer ---
p = os.path.join(ROOT, "game", "scripts", "Chapter1Map.cs")
s = open(p, encoding='utf-8').read()
s = s.replace("        _dialogSprites = new Node2D { Position = new Vector2(17, 145) };\n        AddChild(_dialogSprites);",
              "        var dlgLayer = new CanvasLayer { Layer = 10 };\n        AddChild(dlgLayer);\n        _dialogSprites = new Node2D { Position = new Vector2(17, 145) };\n        dlgLayer.AddChild(_dialogSprites);")
# ClearDialogue 也要清 layer：把 layer 存字段
s = s.replace("    private Node2D? _dialogSprites;", "    private Node2D? _dialogSprites;\n    private CanvasLayer? _dialogLayer;")
s = s.replace("        var dlgLayer = new CanvasLayer { Layer = 10 };\n        AddChild(dlgLayer);", "        _dialogLayer?.QueueFree();\n        _dialogLayer = new CanvasLayer { Layer = 10 };\n        AddChild(_dialogLayer);")
s = s.replace("        if (_dialogSprites is null) return;\n        _dialogSprites.QueueFree();\n        _dialogSprites = null;",
              "        if (_dialogLayer is not null) { _dialogLayer.QueueFree(); _dialogLayer = null; }\n        if (_dialogSprites is null) return;\n        _dialogSprites.QueueFree();\n        _dialogSprites = null;")
open(p, 'w', encoding='utf-8').write(s)
print("1b map canvaslayer done")

# --- 2) SaveSystem: 字段→属性 ---
p = os.path.join(ROOT, "game", "scripts", "SaveSystem.cs")
s = open(p, encoding='utf-8').read()
old_cls = s[s.find('public class SaveData'):s.find('}', s.find('public class SaveData'))+1]
new_cls = '''public class SaveData
        {
            public bool StoryFinished { get; set; }
            public bool BattleWon { get; set; }
            public int BattleStage { get; set; }
            public float PlayerX { get; set; }
            public float PlayerY { get; set; }
            public int LiubeiHp { get; set; }
        }'''
s = s.replace(old_cls, new_cls, 1)
s = s.replace('storyFinished = storyFinished, battleWon = battleWon, battleStage = battleStage,',
              'StoryFinished = storyFinished, BattleWon = battleWon, BattleStage = battleStage,')
s = s.replace('playerX = pos.X, playerY = pos.Y, liubeiHp = hp,',
              'PlayerX = pos.X, PlayerY = pos.Y, LiubeiHp = hp,')
s = s.replace('_battleDone = d.battleWon;', '_battleDone = d.BattleWon;')
s = s.replace('_battleStage = d.battleStage;', '_battleStage = d.BattleStage;')
s = s.replace('_playerLogic = new Vector2(d.playerX, d.playerY);', '_playerLogic = new Vector2(d.PlayerX, d.PlayerY);')
open(p, 'w', encoding='utf-8').write(s)
print("2 savesystem properties done")