#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
validate.py v0.1 —— 地图提取结果 vs Mesen 运行态截图 逐格比对

输入:
  --map-json  map_extract.py 输出的 JSON
  --mesen-dir Mesen 采集目录（含 chr.bin / pal.txt / nt0.csv）
  --scroll-y  要比对的 scrollY（像素）

输出: 逐格差异数 + 差异位置图
"""

import argparse
import csv
import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
# NES 调色板（和复刻一致）
with open(ROOT / "rotk-myriad" / "data" / "assets" / "palette.json", "r", encoding="utf-8") as f:
    PAL_JSON = json.load(f)
NES_PAL = [(c[0], c[1], c[2]) for c in PAL_JSON["raw"]]
# 官方 NES 调色板索引 -> 复刻 RGB
PAL_INDEX_RAW = [
    0x0F, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06,
    0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E,
]


def load_chr(chr_path):
    """读 CHR ROM，返回 256 个 tile，每个 tile = 8x8 像素 2bpp 数组"""
    data = Path(chr_path).read_bytes()
    tiles = []
    for i in range(len(data) // 16):
        tile = [[0] * 8 for _ in range(8)]
        base = i * 16
        for row in range(8):
            lo = data[base + row]
            hi = data[base + row + 8]
            for col in range(8):
                bit = 7 - col
                pixel = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
                tile[row][col] = pixel
        tiles.append(tile)
    return tiles


def load_pal(pal_path):
    """读 32 字节调色板（4 组 x 4 色），返回 4x4 的 NES 色索引值"""
    data = Path(pal_path).read_bytes()
    groups = []
    for g in range(4):
        colors = []
        for c in range(4):
            v = data[g * 4 + c] & 0x3F
            if v in (0x1D, 0x2D, 0x3D):
                v = 0x0F  # 黑
            colors.append(v)
        groups.append(colors)
    return groups


def render_tile(tiles, chr_base, pal_group, pal, tile_idx, flip_x=False, flip_y=False):
    """渲染一个 tile，返回 8x8 RGB 图像数组"""
    t = tiles[chr_base + tile_idx]
    img = [[(0, 0, 0)] * 8 for _ in range(8)]
    for r in range(8):
        for c in range(8):
            pi = t[r][c]
            if pi == 0:
                # 透明/背景色 = group 第 0 色
                col_idx = pal[pal_group][0]
            else:
                col_idx = pal[pal_group][pi]
            rgb = NES_PAL[col_idx] if col_idx < len(NES_PAL) else (0, 0, 0)
            rr = r if not flip_y else 7 - r
            cc = c if not flip_x else 7 - c
            img[rr][cc] = rgb
    return img


def load_mesen_nt(nt_csv):
    """读 Mesen 导出的 NT CSV (32x30 = 960 entries of tile_idx)"""
    tiles = []
    with open(nt_csv, "r", encoding="utf-8-sig") as f:
        for row in csv.reader(f):
            if not row:
                continue
            tiles.append([int(x, 16) for x in row])
    return tiles


def load_mesen_attr(attr_txt):
    """读 Mesen nt0_attr.txt 格式：一行 CSV 十六进制字节
    NES BG attr table = 64 bytes (8x8 attrs, 每 attr 对应 4x4 像素 = 2x2 tiles)
    32x30 tiles → attr 表 8 列 x 8 行（底部 2 行 tile 不用）
    返回 32x30 的 palette group 矩阵
    """
    with open(attr_txt, "r", encoding="utf-8-sig") as f:
        line = f.readline().strip()
    bytes_list = [int(x, 16) for x in line.split(",") if x.strip()]
    # NES attr table: 64 bytes 排列成 8x8
    # 每 byte 控制 2x2 tile 区域:
    #   位 7-6 = 左上 tile 的 palette (组内索引)
    #   位 5-4 = 右上 tile
    #   位 3-2 = 左下 tile
    #   位 1-0 = 右下 tile
    attr_cols = 8
    attr_rows = 8
    tile_cols = 32
    tile_rows = 30
    groups = [[0] * tile_cols for _ in range(tile_rows)]
    for ay in range(attr_rows):
        for ax in range(attr_cols):
            idx = ay * attr_cols + ax
            if idx >= len(bytes_list):
                continue
            byte = bytes_list[idx]
            g_tl = (byte >> 6) & 0x03
            g_tr = (byte >> 4) & 0x03
            g_bl = (byte >> 2) & 0x03
            g_br = byte & 0x03
            ty = ay * 2
            tx = ax * 4  # 每 attr byte 水平跨 4 个 tile？不对
            # NES attr: 每 byte = 2x2 tile 区域
            # 水平: 每 byte 跨 2 tile → 32 tile / 2 = 16 byte 列？不对
            # 实际 NES PPU: attr table 64 bytes = 8x8 格，每格控制 4x4 pixel = 2x2 tile
            # → 32 tile / 2 = 16 列? 不对 8*4=32 像素列数 但 tile 是 8x8
            # 重新想: 1 attr byte = 2x2 个 tile → 32 tile / 2 = 16 attr byte/行
            # 但总 64 byte → 64 / 16 = 4 行？30 tile / 2 = 15 attr 行 = 240 byte
            # 这和 64 byte 不符
            # 正解: NES BG 有 4 个 attr table 各 64 byte？不
            # 让我们直接从 nt0.csv 的 tile 数反推：32x30 = 960 tiles
            # attr 应该是 960 / 4 = 240 字节 = 8 列 x 30 行？
            # 先看 bytes_list 长度
            pass
    # v0.1 简化：bytes_list 如果是 64 字节 → 8x8 attr，每格 = 4x4 tile 区域
    # 240 字节 → 8 列 x 30 行，每格 = 4x1 tile 区域
    # 用 240 字节假设 (8 列 x 30 行, 每列 4 tile)
    if len(bytes_list) >= 240:
        groups = [[0] * tile_cols for _ in range(tile_rows)]
        for y in range(tile_rows):
            for x_byte in range(8):
                if y * 8 + x_byte >= len(bytes_list):
                    continue
                byte = bytes_list[y * 8 + x_byte]
                # 一个 byte 含 4 个 2-bit group，对应 4 个 tile 列
                for i in range(4):
                    g = (byte >> (6 - i * 2)) & 0x03
                    tx = x_byte * 4 + i
                    if tx < tile_cols:
                        groups[y][tx] = g
        return groups
    elif len(bytes_list) == 64:
        # 64-byte 标准 NES attr table
        groups = [[0] * tile_cols for _ in range(tile_rows)]
        for ay in range(8):
            for ax in range(8):
                byte = bytes_list[ay * 8 + ax]
                g_tl = (byte >> 6) & 0x03
                g_tr = (byte >> 4) & 0x03
                g_bl = (byte >> 2) & 0x03
                g_br = byte & 0x03
                ty0 = ay * 4
                tx0 = ax * 4
                for dy in range(4):
                    for dx in range(4):
                        ty = ty0 + dy
                        tx = tx0 + dx
                        if ty < tile_rows and tx < tile_cols:
                            if dy < 2 and dx < 2:
                                g = g_tl
                            elif dy < 2 and dx >= 2:
                                g = g_tr
                            elif dy >= 2 and dx < 2:
                                g = g_bl
                            else:
                                g = g_br
                            groups[ty][tx] = g
        return groups
    else:
        # fallback: 返回全 0
        return [[0] * 32 for _ in range(30)]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--map-json", required=True)
    parser.add_argument("--mesen-dir", required=True, help="Mesen 采集目录")
    parser.add_argument("--scroll-y", type=int, default=0, help="Mesen 帧的 scrollY (像素)")
    parser.add_argument("--out-img", default=None, help="差异图输出路径")
    args = parser.parse_args()

    # 加载 ROM 提取结果
    with open(args.map_json, "r", encoding="utf-8") as f:
        mdata = json.load(f)

    # 加载 Mesen 帧
    mesen_dir = Path(args.mesen_dir)
    tiles = load_chr(mesen_dir / "chr.bin")
    pal = load_pal(mesen_dir / "pal.txt")
    nt = load_mesen_nt(mesen_dir / "nt0.csv")
    attrs = load_mesen_attr(mesen_dir / "nt0_attr.txt")

    # Mesen 帧是 32 列 x 30 行 tile
    screen_cols = 32
    screen_rows = 30
    scroll_tile_y = args.scroll_y // 8

    # 对比：提取的 tile grid 绝对坐标 (x, y+scroll_tile_y) vs Mesen NT
    diff_count = 0
    diff_map = [[False] * screen_cols for _ in range(screen_rows)]

    for sy in range(screen_rows):
        abs_y = scroll_tile_y + sy
        if abs_y >= len(mdata["tiles"]):
            continue
        row = mdata["tiles"][abs_y]
        for sx in range(screen_cols):
            if sx >= len(row):
                continue
            cell = row[sx]
            rom_tile = int(cell.split("/")[0], 16)
            rom_group = int(cell.split("g")[1])
            mesen_tile = nt[sy][sx] if sy < len(nt) and sx < len(nt[sy]) else -1
            mesen_group = attrs[sy][sx] if sy < len(attrs) and sx < len(attrs[sy]) else -1
            if rom_tile != mesen_tile or rom_group != mesen_group:
                diff_count += 1
                diff_map[sy][sx] = True

    total = screen_cols * screen_rows
    match_rate = (total - diff_count) / total * 100
    print(f"[validate] scrollY={args.scroll_y}  total={total}  diff={diff_count}  match={match_rate:.2f}%")

    # 输出差异图
    if args.out_img:
        img = Image.new("RGB", (screen_cols * 8, screen_rows * 8))
        px = img.load()
        chr_base = 0  # BG 页
        for sy in range(screen_rows):
            abs_y = scroll_tile_y + sy
            for sx in range(screen_cols):
                if diff_map[sy][sx]:
                    # 红色标记差异
                    for r in range(8):
                        for c in range(8):
                            px[sx * 8 + c, sy * 8 + r] = (255, 0, 0)
                else:
                    # 用 Mesen tile 渲染
                    if sy < len(nt) and sx < len(nt[sy]):
                        t = render_tile(tiles, chr_base, attrs[sy][sx], pal, nt[sy][sx])
                        for r in range(8):
                            for c in range(8):
                                px[sx * 8 + c, sy * 8 + r] = t[r][c]
        out_path = Path(args.out_img)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        img.save(out_path)
        print(f"[validate] 差异图 -> {out_path}")


if __name__ == "__main__":
    main()
