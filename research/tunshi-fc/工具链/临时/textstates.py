#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""textstates.py — 从连续 nt_*.csv 中检测文本框状态变化点
签名 = 指定区域(默认 rows 12-24, cols 2-29)的 NT 值；相邻帧签名变化→新状态。
输出: 每次状态变化的帧号列表（每个状态取首帧）。
用法: python textstates.py <目录> [--r0 12 --r1 24 --c0 2 --c1 29]
"""
import csv, sys, os, glob, re, argparse

ap = argparse.ArgumentParser()
ap.add_argument('dir')
ap.add_argument('--r0', type=int, default=12)
ap.add_argument('--r1', type=int, default=24)
ap.add_argument('--c0', type=int, default=2)
ap.add_argument('--c1', type=int, default=29)
args = ap.parse_args()

files = sorted(glob.glob(os.path.join(args.dir, 'nt_*.csv')))
prev = None
states = []
for f in files:
    rows = list(csv.reader(open(f, encoding='utf-8')))
    sig = tuple(tuple(rows[r][c] for c in range(args.c0, args.c1 + 1)) for r in range(args.r0, min(args.r1, len(rows))))
    if sig != prev:
        m = re.search(r'nt_(\d+)\.csv', f)
        states.append((int(m.group(1)), f))
        prev = sig

print('共 %d 帧 / %d 个不同状态:' % (len(files), len(states)))
for fr, f in states:
    print(fr, os.path.basename(f))