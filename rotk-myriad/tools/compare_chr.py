# -*- coding: utf-8 -*-
"""对比各阶段 CHR dump，找出图块变化的阶段（说明场景切换了），
并统计每阶段非空 tile 数 + 哈希，识别武将立绘（大图块连续区域）。
"""
import os, hashlib
from PIL import Image

DUMP = os.path.join(os.path.dirname(__file__), "dump")
files = sorted([f for f in os.listdir(DUMP) if f.startswith("chr_") and f.endswith(".bin")])

def tile_hash(chr_data):
    """返回 tile 级哈希集合，用于对比"""
    return [hashlib.md5(chr_data[i*16:(i+1)*16]).hexdigest() for i in range(len(chr_data)//16)]

def nonempty(chr_data):
    return sum(1 for i in range(len(chr_data)//16) if any(b != 0 for b in chr_data[i*16:(i+1)*16]))

base = None
print(f"{'file':24s} {'nonempty':>8s} {'changed_tiles':>13s}")
for f in files:
    d = open(os.path.join(DUMP, f), "rb").read()
    th = tile_hash(d)
    ne = nonempty(d)
    if base is None:
        changed = "-"
        base = th
    else:
        changed = sum(1 for a,b in zip(th, base) if a != b)
    print(f"{f:24s} {ne:8d} {str(changed):>13s}")

# 找出与标题屏差异最大的阶段（可能含武将立绘）
print("\n=== 与 title 差异排序 ===")
title = tile_hash(open(os.path.join(DUMP, "chr_0_title.bin"), "rb").read())
diffs = []
for f in files:
    if f == "chr_0_title.bin": continue
    th = tile_hash(open(os.path.join(DUMP, f), "rb").read())
    diffs.append((f, sum(1 for a,b in zip(th,title) if a!=b)))
diffs.sort(key=lambda x:-x[1])
for f, d in diffs:
    print(f"{f:24s} 差异 tile 数: {d}")
