#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""decode_nt.py — nametable CSV → 汉字文本
--font A: 主字库 glyph-table.csv（hanzi_worker > myread > old_fontmap）
--font B: 页66对话字库 fontB-identity.csv（hanzi_final > inferred_hanzi > visual_hanzi）
规律: 16x16 字 = NT 四角 (r,c)=T, (r,c+1)=T+2, (r+1,c)=T+1, (r+1,c+1)=T+3
用法: python decode_nt.py --font B <nt.csv> [更多.csv ...]
"""
import csv, sys, os, argparse

BASE = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色'


def load(font):
    G = {}
    if font == 'A':
        for row in csv.DictReader(open(os.path.join(BASE, 'glyph-table.csv'), encoding='utf-8')):
            h = (row.get('hanzi_worker') or '').strip() or (row.get('hanzi_myread') or '').strip() or (row.get('hanzi_old_fontmap') or '').strip()
            if h:
                G[int(row['glyph_id_dec'])] = h
    else:
        for row in csv.DictReader(open(os.path.join(BASE, 'fontB-identity.csv'), encoding='utf-8')):
            h = (row.get('hanzi_final') or '').strip() or (row.get('inferred_hanzi') or '').strip() or (row.get('visual_hanzi') or '').strip()
            if h and h != '无':
                G[int(row['fontB_id_hex'], 16)] = h
    return G


def decode(path, G):
    rows = list(csv.reader(open(path, encoding='utf-8')))
    out = []
    for r in range(len(rows) - 1):
        line = []
        for c in range(31):
            try:
                v = int(rows[r][c], 16)
            except ValueError:
                continue
            if not (0 <= v <= 0xFF):
                continue
            try:
                v2 = int(rows[r][c + 1], 16); v1 = int(rows[r + 1][c], 16); v3 = int(rows[r + 1][c + 1], 16)
            except (ValueError, IndexError):
                continue
            if v2 == (v + 2) & 0xFF and v1 == (v + 1) & 0xFF and v3 == (v + 3) & 0xFF:
                line.append((c, G.get(v, '<g%02X>' % v)))
        if line:
            out.append('r%02d: %s' % (r, ''.join(ch for _, ch in line)))
    return out


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--font', default='B', choices=['A', 'B'])
    ap.add_argument('files', nargs='+')
    args = ap.parse_args()
    G = load(args.font)
    for p in args.files:
        print('=====', os.path.basename(p), '(fontB)' if args.font == 'B' else '(fontA)')
        print('\n'.join(decode(p, G)) or '(无文本)')