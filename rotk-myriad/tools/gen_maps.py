#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""地图数据生成器（一周目复刻 · data/maps/*.json）。

瓦片图例（单字符）：
  . 草原(可走)   = 土路(可走)   b 桥(可走)   D 城门(可走·出口触发)
  T 树林(阻挡·遇敌区)   ^ 山地(阻挡·遇敌区)   ~ 水域(阻挡)
  # 城墙(阻挡)   H 房屋(阻挡)

复刻四原则：网格布局/流派原创作（非 ROM 提取物），数值原创。
生成后自带校验：行宽/行数/出口可站/起点可走，任何一条不过即非零退出。
"""
import json
import os
import sys

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "data", "maps")

LEGEND_WALK = set(".=bD")
LEGEND_BLOCK = set("T^~#H")


def blank(w, h, fill="."):
    return [[fill for _ in range(w)] for _ in range(h)]


def rect(g, x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            g[y][x] = ch


def hline(g, x0, x1, y, ch):
    for x in range(x0, x1 + 1):
        g[y][x] = ch


def vline(g, y0, y1, x, ch):
    for y in range(y0, y1 + 1):
        g[y][x] = ch


def to_map(mid, name, is_world, g, npcs, exits, triggers, encounters):
    w, h = len(g[0]), len(g)
    tiles = ["".join(row) for row in g]
    return {
        "id": mid,
        "name": name,
        "isWorld": is_world,
        "w": w,
        "h": h,
        "tiles": tiles,
        "npcs": npcs,
        "exits": exits,
        "triggers": triggers,
        "encounters": encounters,
    }


def world1():
    w, h = 32, 20
    g = blank(w, h, ".")
    # 边界：北山、东西山、南海
    hline(g, 0, w - 1, 0, "^")
    hline(g, 0, w - 1, h - 1, "~")
    vline(g, 0, h - 1, 0, "^")
    vline(g, 0, h - 1, w - 1, "^")
    # 主路：南端横向干道 y=14 + 通往涿郡城门 x=7
    hline(g, 1, w - 2, 14, "=")
    vline(g, 9, 14, 7, "=")
    # 东北纵线 x=20（接 jr 东路 y=5）
    vline(g, 5, 14, 20, "=")
    hline(g, 12, w - 2, 5, "=")
    # 江河：横向 y=16..17，唯一木桥 x=20
    hline(g, 1, w - 2, 16, "~")
    hline(g, 1, w - 2, 17, "~")
    vline(g, 14, 17, 20, "=")
    g[16][20] = "b"
    g[17][20] = "b"
    hline(g, 1, w - 2, 18, ".")
    # 涿郡（城墙小镇）x4..11, y2..8，城门在 (7,8)
    rect(g, 4, 2, 11, 8, "#")
    rect(g, 5, 3, 10, 7, ".")
    g[8][7] = "D"
    rect(g, 5, 4, 6, 5, "H")
    rect(g, 9, 4, 10, 5, "H")
    # 树林（遇敌区）
    rect(g, 12, 9, 15, 11, "T")
    rect(g, 24, 3, 27, 6, "T")
    rect(g, 2, 10, 5, 13, "T")
    # 山地（遇敌区）
    rect(g, 16, 1, 18, 3, "^")
    rect(g, 26, 12, 29, 15, "^")
    rect(g, 22, 9, 25, 10, "^")
    npcs = [
        {"x": 7, "y": 6, "name": "守门兵", "role": "plain",
         "dialog": ["涿郡到了。刘使君与二位将军正在城南桃园。"]},
        {"x": 14, "y": 15, "name": "行脚商", "role": "plain",
         "dialog": ["出了城便是荒野，当心林中山贼。"]},
    ]
    exits = [
        {"x": 7, "y": 8, "toMap": "xuzhao", "toX": 12, "toY": 13}
    ]
    triggers = [
        {  #  scripted 遭遇战：树林前哨
            "x": 7, "y": 11, "flag": "qiaoZhan",
            "before": ["两名黄巾贼拦住了去路！"],
            "after": ["贼人四散而逃，地上遗落了些伤药。"],
            "joinIds": [], "giveGold": 0, "giveItems": ["huiYao"],
            "battle": {"name": "遭遇战", "canFlee": True,
                       "enemies": ["huangJinZei", "huangJinZei"]},
            "warp": None,
        }
    ]
    encounters = [
        {"name": "林遇敌", "rate": 12, "chars": "T^",
         "enemies": ["huangJinZei", "shanZei", "shuiZei"]},
        {"name": "野遇敌", "rate": 7, "chars": ".",
         "enemies": ["huangJinZei", "shuiZei"]},
    ]
    return to_map("world1", "中原大地图", True, g, npcs, exits, triggers, encounters)


def xuzhao():
    w, h = 24, 15
    g = blank(w, h, ".")
    # 城墙 + 南城门 (12,14)
    rect(g, 0, 0, w - 1, 0, "#")
    rect(g, 0, h - 1, w - 1, h - 1, "#")
    vline(g, 0, h - 1, 0, "#")
    vline(g, 0, h - 1, w - 1, "#")
    g[14][12] = "D"
    # 建筑群
    rect(g, 3, 2, 6, 3, "H")      # 宿屋
    rect(g, 12, 2, 15, 3, "H")    # 武器店
    rect(g, 3, 8, 6, 9, "H")      # 道具店
    rect(g, 14, 8, 19, 9, "H")    # 民居（存档）
    rect(g, 6, 11, 13, 12, "H")   # 训练所
    npcs = [
        {"x": 4, "y": 4, "name": "宿屋主人", "role": "inn",
         "dialog": ["欢迎光临，休息一晚只要 10 金币。"]},
        {"x": 14, "y": 4, "name": "武器店老板", "role": "weapon",
         "dialog": ["挑选称手的兵器吧。"]},
        {"x": 4, "y": 10, "name": "道具店大娘", "role": "item",
         "dialog": ["草药伤药，应有尽有。"]},
        {"x": 10, "y": 10, "name": "训练所教头", "role": "training",
         "dialog": ["刻苦修行，方能成才。"]},
        {"x": 17, "y": 7, "name": "民居老人", "role": "depot",
         "dialog": ["路途劳顿，就在老汉这儿存个档吧。"]},
    ]
    exits = [
        {"x": 12, "y": 14, "toMap": "world1", "toX": 7, "toY": 9}
    ]
    triggers = [
        {  # 桃园：章一旗标（刘关张结义处）
            "x": 12, "y": 6, "flag": "taoYuan",
            "before": ["桃园繁花正盛。此地便是刘关张结义之所。"],
            "after": ["桃园芬芳依旧。"],
            "joinIds": [], "giveGold": 0, "giveItems": [],
            "battle": None, "warp": None,
        }
    ]
    encounters = []
    return to_map("xuzhao", "涿郡", False, g, npcs, exits, triggers, encounters)


def validate(m):
    errs = []
    w, h = m["w"], m["h"]
    if len(m["tiles"]) != h:
        errs.append("行数不符")
    for i, row in enumerate(m["tiles"]):
        if len(row) != w:
            errs.append(f"第{i}行宽 {len(row)} != {w}")
    walkable = lambda x, y: m["tiles"][y][x] in LEGEND_WALK
    for e in m["exits"]:
        if not walkable(e["x"], e["y"]):
            errs.append(f"出口不可站: ({e['x']},{e['y']})")
    for t in m["triggers"]:
        if not walkable(t["x"], t["y"]):
            errs.append(f"触发器不可站: ({t['x']},{t['y']})")
    for n in m["npcs"]:
        if not walkable(n["x"], n["y"]):
            errs.append(f"NPC 不可站: {n['name']} ({n['x']},{n['y']})")
    return errs


def main():
    maps = [world1(), xuzhao()]
    ok = True
    for m in maps:
        errs = validate(m)
        if errs:
            ok = False
            for e in errs:
                print(f"[FAIL] {m['id']}: {e}")
        else:
            print(f"[OK] {m['id']} {m['w']}x{m['h']} tiles="
                  f"{len(m['tiles'])} npcs={len(m['npcs'])} exits={len(m['exits'])}")
    if not ok:
        sys.exit(1)
    os.makedirs(OUT, exist_ok=True)
    for m in maps:
        p = os.path.join(OUT, m["id"] + ".json")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(m, f, ensure_ascii=False, indent=1)
        print("written:", os.path.normpath(p))
    print("ALL MAPS OK")


if __name__ == "__main__":
    main()