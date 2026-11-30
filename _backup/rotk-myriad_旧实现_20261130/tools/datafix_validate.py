# -*- coding: utf-8 -*-
"""#63 数据侧修复验收脚本：旗标链 / JoinIds / GiveItems / Warp / 重叠 / 死字段 检查"""
import json, glob, os, sys, re

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'game', 'data')
BASE = os.path.normpath(BASE)
ERR = []
OK = [0]

def load(p):
    with open(p, encoding='utf-8') as f:
        return json.load(f)

maps = {}
for p in glob.glob(os.path.join(BASE, 'maps', '*.json')):
    m = load(p)
    maps[m['Id']] = m
    OK[0] += 1
generals = {g['Id']: g for g in load(os.path.join(BASE, 'generals.json'))}
items = {i['Id']: i for i in load(os.path.join(BASE, 'items.json'))}
chapters = load(os.path.join(BASE, 'story', 'chapters.json'))
OK[0] += 3

# ---- 1. 旗标链收集：写入点 + 章节链 + 代码硬编码 ----
writable = set()
for mid, m in maps.items():
    for t in m.get('Triggers', []):
        if t.get('SetFlag'): writable.add(t['SetFlag'])
        for f in t.get('SetFlags', []) or []: writable.add(f)
        for c in t.get('Choices', []) or []:
            if c.get('SetFlag'): writable.add(c['SetFlag'])
    for n in m.get('Npcs', []):
        if n.get('SetFlag'): writable.add(n['SetFlag'])
        for c in n.get('Choices', []) or []:
            if c.get('SetFlag'): writable.add(c['SetFlag'])
for ch in chapters:
    writable.add(ch['StartFlag']); writable.add(ch['EndFlag'])
# 章节链机制：ch{n}_end 写入 -> ch{n+1}_begin 自动解锁（ApplyStoryFlag）
ends = {ch['EndFlag'] for ch in chapters}
begins = {ch['StartFlag'] for ch in chapters}
for ch in chapters:
    if ch['EndFlag'] in writable:
        writable.add(ch['StartFlag'])
# 代码硬编码：pt{n}（NG+ 周目标记）、ch1_begin（NewGame）、pt{cycle}_flag_*（终章链展开）
writable |= {'ch1_begin'}
writable |= {'pt1', 'pt2', 'pt3', 'pt4'}
writable |= {'pt{cycle}_flag_clear', 'pt{cycle}_flag_ng'}

def trace(flag, where):
    if flag in writable or re.fullmatch(r'pt\d+', flag) or flag.startswith('pt{cycle}'):
        return
    ERR.append(f'旗标不可追溯: {flag}  ({where})')

# ---- 2. 遍历所有触发器/NPC ----
WALKABLE_WORLD = lambda c: c not in 'mw'
WALKABLE_TOWN = lambda c: c not in '#WTCKBXZGYLSsPpVvHhRr'

for mid, m in maps.items():
    tiles = m['Tiles']; W, H = m['W'], m['H']
    walkable = WALKABLE_WORLD if m.get('IsWorld') else WALKABLE_TOWN
    def tile(x, y):
        return tiles[y][x] if 0 <= y < len(tiles) and 0 <= x < len(tiles[y]) else None
    occ = {}
    for e in m.get('Exits', []): occ[(e['X'], e['Y'])] = 'Exit'
    for n in m.get('Npcs', []): occ.setdefault((n['X'], n['Y']), 'NPC')
    for t in m.get('Triggers', []): occ.setdefault((t['X'], t['Y']), 'Trigger')

    for t in m.get('Triggers', []):
        where = f'{mid}.Trigger[{t["Flag"]}]'
        x, y = t['X'], t['Y']
        if not (0 <= x < W and 0 <= y < H): ERR.append(f'{where} 越界 ({x},{y})')
        elif not walkable(tile(x, y)): ERR.append(f'{where} 落在阻挡格 ({x},{y}) tile={tile(x,y)}')
        if t.get('NeedFlag'): trace(t['NeedFlag'], where)
        if t.get('SetFlag'): trace(t['SetFlag'], where)
        for f in t.get('SetFlags', []) or []: trace(f, where)
        for j in t.get('JoinIds', []) or []:
            g = generals.get(j)
            if g is None: ERR.append(f'{where} JoinIds 不存在: {j}')
            elif g.get('Enemy'): ERR.append(f'{where} JoinIds 为敌将: {j}')
        for gi in t.get('GiveItems', []) or []:
            iid = gi.split(':')[0]
            if iid not in items: ERR.append(f'{where} GiveItems 物品不存在: {iid}')
        w = t.get('Warp')
        if w:
            tm = w['ToMap']; tx, ty = w['ToX'], w['ToY']
            if tm not in maps: ERR.append(f'{where} Warp 目标图不存在: {tm}')
            else:
                tt = maps[tm]['Tiles']
                c = tt[ty][tx] if 0 <= ty < len(tt) and 0 <= tx < len(tt[ty]) else None
                if c is None: ERR.append(f'{where} Warp 落点越界 {tm}({tx},{ty})')
                elif not (WALKABLE_WORLD(c) if maps[tm].get('IsWorld') else WALKABLE_TOWN(c)):
                    ERR.append(f'{where} Warp 落点为阻挡格 {tm}({tx},{ty}) tile={c}')
                for om in maps.values():
                    for o in om.get('Triggers', []) + om.get('Npcs', []):
                        if om['Id'] == tm and o['X'] == tx and o['Y'] == ty:
                            ERR.append(f'{where} Warp 落点与 {tm} 对象重叠 ({tx},{ty})')

    for n in m.get('Npcs', []):
        where = f'{mid}.NPC[{n["Name"]}]'
        x, y = n['X'], n['Y']
        if not (0 <= x < W and 0 <= y < H): ERR.append(f'{where} 越界 ({x},{y})')
        elif not walkable(tile(x, y)): ERR.append(f'{where} 落在阻挡格 ({x},{y}) tile={tile(x,y)}')
        for j in n.get('JoinIds', []) or []:
            g = generals.get(j)
            if g is None: ERR.append(f'{where} JoinIds 不存在: {j}')
            elif g.get('Enemy'): ERR.append(f'{where} JoinIds 为敌将: {j}')
        for gi in n.get('GiveItems', []) or []:
            iid = gi.split(':')[0]
            if iid not in items: ERR.append(f'{where} GiveItems 物品不存在: {iid}')

    # 同格冲突（NPC 与触发器；两个触发器同格若互斥链则允许，仅报 NPC 重叠）
    npc_cells = [(n['X'], n['Y'], n['Name']) for n in m.get('Npcs', [])]
    for t in m.get('Triggers', []):
        for nx, ny, name in npc_cells:
            if (t['X'], t['Y']) == (nx, ny):
                ERR.append(f'{mid}: NPC[{name}] 与触发器[{t["Flag"]}] 同格 ({nx},{ny})')

    # 出口校验
    for e in m.get('Exits', []):
        where = f'{mid}.Exit({e["X"]},{e["Y"]})'
        c = tile(e['X'], e['Y'])
        if c is None: ERR.append(f'{where} 越界')
        elif not walkable(c): ERR.append(f'{where} 落在阻挡格 tile={c}')
        if e['ToMap'] not in maps: ERR.append(f'{where} 目标图不存在: {e["ToMap"]}')

# ---- 3. 死字段 / 占位文案残留 ----
for p in glob.glob(os.path.join(BASE, 'maps', '*.json')):
    s = open(p, encoding='utf-8').read()
    for bad in ['"Gold":', '"Items":', '制作中', '(_,)', '"Items:1"']:
        if bad in s: ERR.append(f'{os.path.basename(p)} 残留: {bad}')

# ---- 4. 通关连通性模拟：从 world1 出发，章 begin 门控的传送器可达性 ----
start = maps['world1']
reach = {('world1', 10, 12)}
frontier = list(reach)
while frontier:
    mid, x, y = frontier.pop()
    m = maps[mid]
    for e in m.get('Exits', []):
        nxt = (e['ToMap'], e['ToX'], e['ToY'])
        if nxt not in reach:
            reach.add(nxt); frontier.append(nxt)
    for t in m.get('Triggers', []):
        w = t.get('Warp')
        if w and (not t.get('NeedFlag') or t['NeedFlag'] in writable or re.fullmatch(r'pt\d+', t['NeedFlag'])):
            nxt = (w['ToMap'], w['ToX'], w['ToY'])
            if nxt not in reach:
                reach.add(nxt); frontier.append(nxt)
comp = {'world1', 'xuzhou', 'cave1', 'jizhou', 'baimapo', 'guanyu_road',
        'xinye', 'bowangpo', 'longzhong', 'changbanpo',
        'jiangxia', 'chibi', 'jingnan', 'yizhou', 'hanzhong', 'jingzhou', 'wuzhangyuan'}
seen_maps = {r[0] for r in reach}
missing = comp - seen_maps
if missing:
    ERR.append(f'连通性缺口（经 Exits+Warp 静态展开不可达）: {sorted(missing)}')

print(f'parse-ok entries: {OK[0]}')
print(f'writable flags: {len(writable)}')
if ERR:
    print(f'FAIL x{len(ERR)}:')
    for e in ERR: print('  -', e)
    sys.exit(1)
print('ALL CHECKS PASSED')
