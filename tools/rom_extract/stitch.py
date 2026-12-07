#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
stitch.py —— 把多帧 NES NT 采集缝合成绝对 tile 网格

为什么需要: 城市/室内地图的 ROM 数据是逐屏写进 NT 的（环形缓冲），
静态数据表里没有整图。唯一权威来源是运行时多帧 NT + scrollY 缝合。

输入: --capture-dir  Mesen 采集目录，内含 sN/ 子目录，每个含
        meta.txt (scroll=(x,y)) / nt0.csv (32x30 tile idx) / nt0_attr.txt (64B attr)
输出: --out  CSV: row,col,tile,pal_group（绝对行 = scrollY/8 + 屏内行）

用法:
  python stitch.py --capture-dir .tmp/mesen_out/city4 --out .tmp/rom_city_grid.csv
"""

import argparse
import csv
import re
from pathlib import Path

SCREEN_COLS = 32
SCREEN_ROWS = 30


def read_meta(p):
    """返回 (scroll_x, scroll_y, vram_v)。vram_v 用于识别过渡帧。"""
    t = Path(p).read_text(encoding="utf-8", errors="replace")
    m = re.search(r"scroll=\((-?\d+),(-?\d+)\)", t)
    if not m:
        return None
    v = re.search(r"vram_v=([0-9A-Fa-f]+)", t)
    return int(m.group(1)), int(m.group(2)), (v.group(1).upper() if v else "")


def read_nt(p):
    rows = []
    with open(p, "r", encoding="utf-8-sig") as f:
        for row in csv.reader(f):
            if not row:
                continue
            rows.append([int(x, 16) for x in row])
    return rows


def read_attr(p):
    """Mesen nt0_attr.txt: 一行 CSV 十六进制字节。
    H1 实测: 该文件是 240 字节 = 逐行 x 8 列布局（每字节 4 个 2-bit group 跨 4 tile 列），
    不是 NES 标准 64B attr table。按 240B 解，不足则回退 64B 标准解。
    """
    line = Path(p).read_text(encoding="utf-8-sig").strip().split("\n")[0]
    data = [int(x, 16) for x in line.split(",") if x.strip()]
    groups = [[0] * SCREEN_COLS for _ in range(SCREEN_ROWS)]

    if len(data) >= 240:
        for y in range(SCREEN_ROWS):
            for xb in range(8):
                idx = y * 8 + xb
                if idx >= len(data):
                    continue
                byte = data[idx]
                for i in range(4):
                    g = (byte >> (6 - i * 2)) & 0x03
                    tx = xb * 4 + i
                    if tx < SCREEN_COLS:
                        groups[y][tx] = g
    elif len(data) == 64:
        for ay in range(8):
            for ax in range(8):
                byte = data[ay * 8 + ax]
                quads = [(byte >> 6) & 3, (byte >> 4) & 3, (byte >> 2) & 3, byte & 3]
                for dy in range(4):
                    for dx in range(4):
                        ty, tx = ay * 4 + dy, ax * 4 + dx
                        if ty < SCREEN_ROWS and tx < SCREEN_COLS:
                            groups[ty][tx] = quads[(0 if dy < 2 else 2) + (0 if dx < 2 else 1)]
    return groups


def stitch(capture_dir):
    """返回 {(abs_row, col): (tile, group)} —— 后采集的帧覆盖先采集的（同格取最新）"""
    base = Path(capture_dir)
    frames = sorted([d for d in base.iterdir() if d.is_dir() and re.fullmatch(r"s\d+", d.name)],
                    key=lambda d: int(d.name[1:]))
    if not frames:
        raise ValueError(f"{capture_dir} 下没有 sN/ 帧目录")

    cells = {}
    used = []
    skipped = []
    for fd in frames:
        meta = read_meta(fd / "meta.txt")
        if not meta:
            skipped.append((fd.name, "no meta"))
            continue
        sx, sy, vv = meta
        # 过滤: scroll_y 必须 8 对齐。非对齐 = 过渡/传送帧（CL-203 实测 s17 y=148）
        # 这类帧的 NT 上半是上一张地图的残留，缝合会污染整段行。
        if sy % 8 != 0:
            skipped.append((fd.name, f"scroll_y={sy} 未 8 对齐"))
            continue
        scroll_tile_row = sy // 8
        nt = read_nt(fd / "nt0.csv")
        attr = read_attr(fd / "nt0_attr.txt")
        for r in range(min(SCREEN_ROWS, len(nt))):
            abs_row = scroll_tile_row + r
            for c in range(min(SCREEN_COLS, len(nt[r]))):
                cells[(abs_row, c)] = (nt[r][c], attr[r][c] if r < len(attr) and c < len(attr[r]) else 0)
        used.append((fd.name, sx, sy, scroll_tile_row))
    return cells, used, skipped


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--capture-dir", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()

    cells, used, skipped = stitch(args.capture_dir)
    if not cells:
        raise SystemExit("没有缝合出任何格")

    rows = sorted({k[0] for k in cells})
    cols = sorted({k[1] for k in cells})
    print(f"[stitch] 帧 {len(used)} 个, 覆盖 {len(rows)} 行 x {len(cols)} 列 = {len(cells)} 格")
    print(f"[stitch] 行范围 {rows[0]}..{rows[-1]}, 列范围 {cols[0]}..{cols[-1]}")
    print(f"[stitch] 采用帧: " + ", ".join(f"{n}({x},{y})->r{tr}" for n, x, y, tr in used))
    if skipped:
        print(f"[stitch] 剔除帧 ({len(skipped)}): " + ", ".join(f"{n}[{r}]" for n, r in skipped))

    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["row", "col", "tile", "pal_group"])
        for r in rows:
            for c in cols:
                if (r, c) in cells:
                    t, g = cells[(r, c)]
                    w.writerow([r, c, f"{t:02X}", f"g{g}"])
    print(f"[stitch] -> {out}")


if __name__ == "__main__":
    main()
