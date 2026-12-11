# -*- coding: utf-8 -*-
# ui_text 全部 ROM 字库渲染值的覆盖校验（HUD 系统字体标签豁免）。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
cm = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ROOT, "game", "assets", "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
cm.update(ext)
inv = set(cm.values())
ut = json.load(open(os.path.join(ROOT, "game", "config", "ui_text.json"), encoding="utf-8"))
def walk(node, path):
    if isinstance(node, str):
        miss = sorted({c for c in node if c not in inv and c not in ' ，！？。「」（）-'})
        if miss: print('MISS', path, ':', ','.join(miss))
    elif isinstance(node, list):
        for i, v in enumerate(node): walk(v, path + '[' + str(i) + ']')
    elif isinstance(node, dict):
        for k, v in node.items(): walk(v, path + '.' + k)
walk(ut, 'ui_text')
print("ui_text coverage check done")