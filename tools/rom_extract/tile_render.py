#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
tile_render.py —— 从 CHR ROM + tile 表 + 调色板渲染 60x60 瓦片 PNG

零手绘：所有像素来自
  chr.bin (CHR ROM 8KB, 256 个 8x8 tile, 2bpp)
  tile-table.csv (group_1D, tile_index -> quad_TL/BL/TR/BR 四个 CHR 编号)
  palette.json / pal.txt (16 组调色板, 每组 4 色)
  nt0_attr.txt (格的 palette group)

60x60 输出 = 15x15 像素 x 4 倍放大（FC 一格 16x16 像素 x ~3.75 倍）
实际: FC 一格 = 16x16 像素（4 个 8x8 CHR tile），复刻 Cell=60 → 每 FC 像素 3.75 倍
用 4 倍 = 64x64 再裁到 60，或直接 15x15 逻辑像素放大 4 倍。

用法:
  python tile_render.py --chr .tmp/mesen_out/city4/s0/chr.bin \
      --pal .tmp/mesen_out/city4/s0/pal.txt \
      --tile-table research/tunshi-fc/数据表/maps/tile-table.csv \
      --out-dir rotk-myriad/assets/tiles/fc \
      --tiles 80:1,0D:3,0D:0,7D:3,90:1
"""

import argparse
import csv
import json
from pathlib import Path

# NES 官方调色板 (RGB)
NES_PAL = [
    (84,84,84),(0,30,116),(8,16,144),(48,0,136),(68,0,100),(92,0,48),(84,4,0),(60,24,0),
    (32,42,0),(8,58,0),(0,64,0),(0,60,0),(0,50,60),(0,0,0),(0,0,0),(0,0,0),
    (152,150,152),(8,76,196),(48,50,236),(92,30,228),(136,20,176),(160,20,100),(152,34,32),(120,60,0),
    (84,90,0),(40,114,0),(8,124,0),(0,118,40),(0,102,120),(0,0,0),(0,0,0),(0,0,0),
    (236,238,236),(76,154,236),(120,124,236),(176,98,236),(228,84,236),(236,88,180),(236,106,100),(212,136,32),
    (160,170,0),(116,196,0),(76,208,32),(56,204,108),(56,180,204),(60,60,60),(0,0,0),(0,0,0),
    (236,238,236),(168,204,236),(188,188,236),(212,178,236),(236,174,236),(236,174,212),(236,180,176),(228,196,144),
    (204,210,120),(180,222,120),(168,226,144),(152,226,180),(160,214,228),(160,162,160),(0,0,0),(0,0,0),
]

# 属性字节的 2-bit group → 调色板组 (0..3)


def load_chr(chr_path):
    """CHR ROM → 256 个 tile, 每个 8x8 的 2bpp 像素值 (0..3)"""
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
                tile[row][col] = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
        tiles.append(tile)
    return tiles


def load_pal(pal_path):
    """pal.txt 是文本 CSV（逗号分隔十六进制），共 32 项 = 8 组 x 4 色 NES 索引。"""
    txt = Path(pal_path).read_text(encoding="utf-8-sig")
    vals = [int(x.strip(), 16) for x in txt.split(",") if x.strip()]
    groups = []
    for g in range(len(vals) // 4):
        groups.append([vals[g * 4 + c] & 0x3F for c in range(4)])
    return groups


def load_tile_table(path, group):
    """tile-table.csv → {tile_index: (quad_TL, quad_BL, quad_TR, quad_BR)}"""
    out = {}
    with open(path, "r", encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            if int(r["group_1D"]) != group:
                continue
            out[int(r["tile_index"])] = (
                int(r["quad_TL"]), int(r["quad_BL"]),
                int(r["quad_TR"]), int(r["quad_BR"]),
            )
    return out


def render_tile_16(chr_tiles, quads, pal_group_colors, flip_h=False):
    """合成 16x16 像素（4 个 8x8 CHR 按 TL/BL/TR/BR 象限排）"""
    tl, bl, tr, br = quads
    img = [[(0, 0, 0)] * 16 for _ in range(16)]
    # 象限顺序: TL(0,0) BL(0,8) TR(8,0) BR(8,8) —— 注意是 TL/BL/TR/BR
    mapping = [(tl, 0, 0), (bl, 0, 8), (tr, 8, 0), (br, 8, 8)]
    for chr_idx, ox, oy in mapping:
        if chr_idx >= len(chr_tiles):
            continue
        t = chr_tiles[chr_idx]
        for r in range(8):
            for c in range(8):
                pi = t[r][c]
                nes_idx = pal_group_colors[pi]
                rgb = NES_PAL[nes_idx] if nes_idx < len(NES_PAL) else (0, 0, 0)
                xx = c if not flip_h else 7 - c
                img[oy + r][ox + xx] = rgb
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--chr", required=True)
    ap.add_argument("--pal", required=True)
    ap.add_argument("--tile-table", required=True)
    ap.add_argument("--out-dir", required=True)
    ap.add_argument("--group", type=int, default=0, help="tile 表 group_1D")
    ap.add_argument("--tiles", required=True, help="tile:pal 逗号分隔, 如 80:1,0D:3")
    # 1:1 口径（用户 2026-12-09）：FC 原始像素放大严格 8×，禁止 7.5×/60px 存量规格
    ap.add_argument("--scale", type=int, default=8, help="放大倍数 (16*scale=边长)，1:1 口径=8")
    ap.add_argument("--crop", type=int, default=128, help="最终边长 (16*8=128)，1:1 口径禁止 60")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    chr_tiles = load_chr(args.chr)
    pal = load_pal(args.pal)
    ttable = load_tile_table(args.tile_table, args.group)
    print(f"[tile_render] CHR {len(chr_tiles)} tile, 调色板 4 组, tile 表 {len(ttable)} 条")

    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    specs = []
    for part in args.tiles.split(","):
        part = part.strip()
        if not part:
            continue
        tv, pv = part.split(":")
        specs.append((int(tv, 16), int(pv)))

    from PIL import Image
    made = 0
    skip = 0
    for tile_val, pal_idx in specs:
        if tile_val not in ttable:
            print(f"  [skip] tile {tile_val:02X} 不在 group {args.group} 表里")
            skip += 1
            continue
        img16 = render_tile_16(chr_tiles, ttable[tile_val], pal[pal_idx % 4])
        # 放大
        size = 16 * args.scale
        big = Image.new("RGB", (size, size))
        px = big.load()
        for y in range(16):
            for x in range(16):
                rgb = img16[y][x]
                for dy in range(args.scale):
                    for dx in range(args.scale):
                        px[x * args.scale + dx, y * args.scale + dy] = rgb
        if args.crop and args.crop != size:
            off = (size - args.crop) // 2
            big = big.crop((off, off, off + args.crop, off + args.crop))
        name = f"fcTile_{tile_val:02X}_g{pal_idx}.png"
        if not args.dry_run:
            big.save(out_dir / name)
        made += 1

    print(f"[tile_render] 生成 {made} 张, 跳过 {skip} 张 -> {out_dir}")


if __name__ == "__main__":
    main()
