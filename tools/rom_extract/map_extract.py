#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
map_extract.py —— 从 ROM 数据表提取指定地图的 tile grid + attr grid

输入:
  --map-id  地图编号（宫殿/市区/世界1等，需先在 MAP_SPECS 里登记）
  --out     输出 JSON 路径
  --img     可选: 同时输出像素参考图（用于人工核对/validate）

数据链:
  map-grid.csv (block_index per cell)
    -> map-blocks.csv / blocks-128B.csv (tile_codes_64 per block, 8x8)
      -> tile-table.csv (4 CHR quadrants per tile)
        -> CHR ROM (8x8 tile pixels)
          + attr-table.csv (palette per quadrant)
            -> 像素图

当前版本 v0.1: 输出 tile_idx grid + palette group grid（2D 数组，每格 "XX/gY"）
            不做像素渲染（留给 sprite_extract / validate）
"""

import argparse
import csv
import json
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA_TABLES = ROOT / "research" / "tunshi-fc" / "数据表" / "maps"

# 已知地图规格（col, row 总数，tile_bank 默认值）
# 逐步扩充：先把宫殿和市区加进去
MAP_SPECS = {
    "xuzhou_palace": {
        "cols": 32,
        "rows": 60,
        "tile_bank": "0x1C",
        "group_1D": 0,  # 运行时 $1D 组寄存器值，宫殿=0
        "source": "Mesen 宫殿捕获 scroll 0-472 + OAM 真值",
    },
    "xuzhou": {
        "cols": 32,
        "rows": 60,
        "tile_bank": "0x1C",
        "group_1D": 0,
        "source": "Mesen 市区 18 帧 scroll 0-336",
    },
    "world1": {
        "cols": 128,
        "rows": 32,
        "tile_bank": "0x04",
        "group_1D": 0,
        "source": "world-grid.csv 世界地图",
    },
}


def read_csv(path):
    """读 CSV，返回 list[dict]"""
    with open(path, "r", encoding="utf-8-sig") as f:
        return list(csv.DictReader(f))


def _norm_bank(val):
    """规范化 tile_bank 值为十进制字符串（blocks-128B.csv 用十进制，map-blocks 用 0x 十六进制）"""
    if isinstance(val, int):
        return str(val)
    s = str(val).strip()
    if s.startswith("0x") or s.startswith("0X"):
        return str(int(s, 16))
    return s


def load_blocks_128b(tile_bank):
    """加载 blocks-128B.csv，按 tile_bank 过滤
    返回: {block_index: {"tile_idx_64": [64 bytes], "attr_bytes_64": [64 bytes]}}
    """
    rows = read_csv(DATA_TABLES / "blocks-128B.csv")
    bank_key = _norm_bank(tile_bank)
    out = {}
    for r in rows:
        if _norm_bank(r["tile_bank_8kb"]) != bank_key:
            continue
        idx = int(r["block_index"], 10) if not r["block_index"].startswith("0x") else int(r["block_index"], 16)
        tile_bytes = bytes.fromhex(r["tile_idx_64_x8"].replace(" ", ""))
        attr_bytes = bytes.fromhex(r["attr_bytes_64_x8"].replace(" ", ""))
        assert len(tile_bytes) == 64, f"block {idx} tile_idx_64 不是 64 字节: {len(tile_bytes)}"
        assert len(attr_bytes) == 64, f"block {idx} attr_bytes_64 不是 64 字节: {len(attr_bytes)}"
        out[idx] = {"tile_idx_64": tile_bytes, "attr_bytes_64": attr_bytes}
    # 也读 override（0x38 bank 的 override 表）
    ov = DATA_TABLES / "blocks-128B-0x38-override.csv"
    if ov.exists():
        for r in read_csv(ov):
            if _norm_bank(r["tile_bank_8kb"]) != bank_key:
                continue
            idx = int(r["block_index"], 16) if r["block_index"].startswith("0x") else int(r["block_index"])
            tile_bytes = bytes.fromhex(r["tile_idx_64_x8"].replace(" ", ""))
            attr_bytes = bytes.fromhex(r["attr_bytes_64_x8"].replace(" ", ""))
            if len(tile_bytes) == 64:
                out[idx] = {"tile_idx_64": tile_bytes, "attr_bytes_64": attr_bytes}
    return out


def load_map_grid_world():
    """世界地图 grid: 128 cols x 32 rows
    返回: 2D list[row][col] = block_index (int)
    """
    rows = read_csv(DATA_TABLES / "world-grid.csv")
    grid = [[0] * 128 for _ in range(32)]
    for r in rows:
        col = int(r["col_0D"])
        row = int(r["row_0F"])
        bidx = int(r["block_index"], 16) if r["block_index"].startswith("0x") else int(r["block_index"])
        if 0 <= col < 128 and 0 <= row < 32:
            grid[row][col] = bidx
    return grid


def load_map_grid_city(cols, rows, tile_bank_hex):
    """城市/室内地图 grid：从 map-blocks.csv + map-grid.csv 拼
    注: map-grid.csv 是世界地图的 grid；城市地图的 grid 在 map-blocks.csv 的 evidence 里？
    实际上城市地图是单 block 或少数 block 拼起来的。
    先简化：返回一个 cols x rows 的 tile grid，用 block 0 的 64 个 tile 填充
    （真实城市地图需要专门解析，v0.1 先验证 block 数据链路通）
    """
    # 城市地图结构：每个城市通常是 1~4 个 block 拼起来
    # v0.1 暂时用第一个 block 演示链路
    blocks = load_blocks_128b(tile_bank_hex)
    if not blocks:
        raise ValueError(f"tile_bank={tile_bank_hex} 没有找到任何 block")
    # 取最小的 block_index 作为起点
    first_idx = min(blocks.keys())
    tile_bytes = blocks[first_idx]["tile_idx_64"]
    attr_bytes = blocks[first_idx]["attr_bytes_64"]
    # block 是 8x8 tile，超出部分重复（仅作链路演示）
    tile_grid = [[0] * cols for _ in range(rows)]
    attr_grid = [[0] * cols for _ in range(rows)]
    for y in range(rows):
        for x in range(cols):
            bi = (y % 8) * 8 + (x % 8)
            tile_grid[y][x] = tile_bytes[bi]
            attr_grid[y][x] = attr_bytes[bi]
    return tile_grid, attr_grid, first_idx


def extract_map(map_id):
    """提取指定地图，返回 dict"""
    if map_id not in MAP_SPECS:
        raise ValueError(f"未知地图: {map_id}，已注册: {list(MAP_SPECS.keys())}")
    spec = MAP_SPECS[map_id]
    cols = spec["cols"]
    rows = spec["rows"]
    bank = _norm_bank(spec["tile_bank"])

    if map_id.startswith("world"):
        block_grid = load_map_grid_world()
        blocks = load_blocks_128b(bank)
        # 世界地图：每格是一个 8x8 block → 展开成 tile grid
        tile_grid = [[0] * (cols * 8) for _ in range(rows * 8)]
        attr_grid = [[0] * (cols * 8) for _ in range(rows * 8)]
        for br in range(rows):
            for bc in range(cols):
                bidx = block_grid[br][bc]
                if bidx not in blocks:
                    continue
                tb = blocks[bidx]["tile_idx_64"]
                ab = blocks[bidx]["attr_bytes_64"]
                for y in range(8):
                    for x in range(8):
                        tile_grid[br * 8 + y][bc * 8 + x] = tb[y * 8 + x]
                        attr_grid[br * 8 + y][bc * 8 + x] = ab[y * 8 + x]
        tile_cols = cols * 8
        tile_rows = rows * 8
    else:
        # 城市/室内地图
        tile_grid, attr_grid, first_block = load_map_grid_city(cols, rows, bank)
        tile_cols = cols
        tile_rows = rows
        block_grid = None

    # 格式化为 "XX/gY" 字符串
    cell_grid = []
    for y in range(tile_rows):
        row = []
        for x in range(tile_cols):
            ti = tile_grid[y][x]
            ag = attr_grid[y][x] & 0x03  # 低 2 位 = palette group
            row.append(f"{ti:02X}/g{ag}")
        cell_grid.append(row)

    result = {
        "map_id": map_id,
        "source": spec["source"],
        "tile_bank": bank,
        "group_1D": spec["group_1D"],
        "cols": tile_cols,
        "rows": tile_rows,
        "tiles": cell_grid,
    }
    return result


def main():
    parser = argparse.ArgumentParser(description="从 ROM 数据表提取地图 tile grid")
    parser.add_argument("--map-id", required=True, help=f"地图编号: {list(MAP_SPECS.keys())}")
    parser.add_argument("--out", required=True, help="输出 JSON 路径")
    parser.add_argument("--img", default=None, help="可选：输出像素参考图路径")
    args = parser.parse_args()

    result = extract_map(args.map_id)
    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(result, f, ensure_ascii=False, indent=2)
    print(f"[OK] 提取 {args.map_id}: {result['cols']}x{result['rows']} tile -> {out_path}")


if __name__ == "__main__":
    main()
