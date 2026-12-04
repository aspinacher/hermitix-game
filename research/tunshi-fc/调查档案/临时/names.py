#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：从 text-runs.csv 分析「名字表」候选。
逻辑：同 bank 内相邻 text run 的间距(gap = next.start - (this.start+this.len))
      若大量 run 的 length 与 gap 呈固定组合 → 疑似定长字符串表（名字/物品名/法术名）。
输出每个 bank 的 (len,gap) 组合排行 + 区间。"""
import csv, collections

rows = list(csv.DictReader(open(r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/text-runs.csv', encoding='utf-8')))
by = collections.defaultdict(list)
for r in rows:
    by[int(r['bank'])].append((int(r['bank_off'], 16), int(r['length']), int(r['file_off'], 16)))
for b in by:
    by[b].sort()

for b in sorted(by):
    rs = by[b]
    if len(rs) < 12:
        continue
    combos = collections.Counter()
    pos = {}
    for i in range(len(rs)-1):
        o, l, f = rs[i]
        no, nl, nf = rs[i+1]
        gap = no - (o + l)
        if 0 <= gap <= 16:
            combos[(l, gap)] += 1
            pos.setdefault((l, gap), []).append(f)
    if not combos:
        continue
    top = combos.most_common(4)
    tot = sum(1 for i in range(len(rs)-1) if 0 <= rs[i+1][0] - (rs[i][0]+rs[i][1]) <= 16)
    print('bank%02d  runs=%d  adjacent(0<=gap<=16)=%d' % (b, len(rs), tot))
    for (l, g), c in top:
        ps = pos[(l, g)]
        print('    len=%2d gap=%d  x%-4d  file %05X .. %05X  (stride=%d)' % (
            l, g, c, ps[0], ps[-1], l+g))