# -*- coding: utf-8 -*-
# 批量重构收尾：config 值修正 + StoryPlayer 冷却语义 + NumF 支持。
import os, json, re
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
# 1) game_config: 冷却改秒语义
gp = os.path.join(ROOT, "game", "config", "game_config.json")
gc = json.load(open(gp, encoding='utf-8'))
gc["story"]["cooldown_next_sec"] = 0.25
gc["story"]["cooldown_reveal_sec"] = 0.2
gc["story"].pop("cooldown_next", None)
gc["story"].pop("cooldown_reveal", None)
json.dump(gc, open(gp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
# 2) GameConfig.cs: 增加 NumF
gp2 = os.path.join(ROOT, "game", "scripts", "GameConfig.cs")
s = open(gp2, encoding='utf-8').read()
if "public static double NumF" not in s:
    anchor = "    public static string Str(string path)"
    numf = """    public static double NumF(string path)
    {
        EnsureCfg();
        var cur = _cfg;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur.GetSingle();
    }

"""
    s = s.replace(anchor, numf + anchor, 1)
    open(gp2, 'w', encoding='utf-8').write(s)
    print("NumF added")
# 3) StoryPlayer.cs: 冷却取值改 NumF
gp3 = os.path.join(ROOT, "game", "scripts", "StoryPlayer.cs")
s3 = open(gp3, encoding='utf-8').read()
s3 = s3.replace('GameConfig.Num("story.cooldown_reveal") / 100.0', 'GameConfig.NumF("story.cooldown_reveal_sec")')
s3 = s3.replace('GameConfig.Num("story.cooldown_next") / 100.0', 'GameConfig.NumF("story.cooldown_next_sec")')
open(gp3, 'w', encoding='utf-8').write(s3)
print("story cooldown fixed")