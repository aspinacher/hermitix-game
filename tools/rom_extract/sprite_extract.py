#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""sprite_extract.py v3 -- 从 ROM 采集帧 OAM + CHR 渲染角色 sprite（8x16 模式）

关键实证（CL-210）：本作 PPU 用 **8x16 sprite 模式**
  证据: OAM 中 y=107 与 y=115 差 8，tile 0x18/0x19 连续
  8x16 模式下:
    - 每项 sprite 占 8x16 像素，由 2 个连续 CHR tile 纵向拼成
    - tile 编号 bit0 被忽略（作 PT 选择: 0=PT0, 1=PT1）
    - tile 对 = (tile & 0xFE, (tile & 0xFE) + 1)
  因此一个 16x16 角色 = 2 个 8x16 sprite（横向相邻）

用法:
  python sprite_extract.py --capture <dir> --out <dir> --name <id> --tile <base_tile>
"""

import argparse
from pathlib import Path
from PIL import Image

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


def load_chr(p):
    """读 8KB CHR RAM，返回 512 个 8x8 tile（PT0 = 0-255, PT1 = 256-511）"""
    data = Path(p).read_bytes()
    tiles = []
    for i in range(len(data) // 16):
        t = [[0] * 8 for _ in range(8)]
        b = i * 16
        for row in range(8):
            lo, hi = data[b + row], data[b + row + 8]
            for col in range(8):
                bit = 7 - col
                t[row][col] = ((lo >> bit) & 1) | (((hi >> bit) & 1) << 1)
        tiles.append(t)
    return tiles


def load_pal(p):
    """pal.txt 是文本 CSV，32 项 = 8 组 x 4 色"""
    txt = Path(p).read_text(encoding="utf-8-sig")
    vals = [int(x.strip(), 16) for x in txt.split(",") if x.strip()]
    return [[vals[i*4 + c] & 0x3F for c in range(4)] for i in range(len(vals)//4)]


def load_oam(p):
    d = Path(p).read_bytes()
    return [(d[i*4], d[i*4+1], d[i*4+2], d[i*4+3]) for i in range(len(d)//4)]


def find_char(oam, base_tile):
    """找角色: 8x16 模式下，两个横向相邻的 sprite（同 y，x 差 8）
    base_tile 应为偶数（bit0 是 PT 标志）"""
    bt = base_tile & 0xFE
    hits = [s for s in oam if s[0] < 240 and (s[1] & 0xFE) == bt]
    if len(hits) < 2:
        return None
    # 取同一行的两个（y 相同）
    hits.sort(key=lambda s: s[3])
    if len(hits) >= 2 and hits[0][0] == hits[1][0]:
        return hits[:2]
    return hits[:2]


def render_8x16(chr_tiles, pal, sprite, scale):
    """渲染一个 8x16 sprite 到 8x16 图块（返回像素矩阵）
    sprite = (y, tile, attr, x); tile bit0 选 PT"""
    y, tile, attr, x = sprite
    pt = 256 if (tile & 1) else 0
    base = pt + (tile & 0xFE)
    pg = attr & 0x03
    colors = pal[pg] if pg < len(pal) else pal[0]
    out = [[None] * 8 for _ in range(16)]
    for half in range(2):
        ti = base + half
        if ti >= len(chr_tiles):
            continue
        t = chr_tiles[ti]
        for r in range(8):
            for c in range(8):
                pi = t[r][c]
                if pi == 0:
                    continue
                nes = colors[pi] if pi < len(colors) else 0
                rgb = NES_PAL[nes] if nes < len(NES_PAL) else (0, 0, 0)
                rr = r
                cc = (7 - c) if (attr & 0x40) else c
                if attr & 0x80:
                    rr = 15 - (half * 8 + r)
                    out[rr][cc] = rgb
                else:
                    out[half * 8 + rr][cc] = rgb
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--capture", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--name", required=True)
    ap.add_argument("--tile", required=True, help="角色左半 sprite 的 tile 编号")
    ap.add_argument("--scale", type=int, default=8)
    args = ap.parse_args()

    bt = int(args.tile, 16) if "0x" in args.tile else int(args.tile)
    cdir = Path(args.capture)
    chr_tiles = load_chr(cdir / "chr.bin")
    pal = load_pal(cdir / "pal.txt")
    oam = load_oam(cdir / "oam.bin")
    print("[sprite] chr=%d tiles, base_tile=0x%02X" % (len(chr_tiles), bt))

    pair = find_char(oam, bt)
    if not pair:
        print("[sprite] 未找到 tile 0x%02X 的角色" % bt)
        return 1
    print("[sprite] 找到 %d 个 sprite: %s" % (len(pair),
          ", ".join("(y=%d,t=0x%02X,x=%d)" % (s[0], s[1], s[3]) for s in pair)))

    SCALE = args.scale
    img = Image.new("RGBA", (16 * SCALE, 16 * SCALE), (0, 0, 0, 0))
    minx = min(s[3] for s in pair)
    for s in pair:
        block = render_8x16(chr_tiles, pal, s, SCALE)
        ox = (s[3] - minx) * SCALE
        for r in range(16):
            for c in range(8):
                rgb = block[r][c]
                if rgb is None:
                    continue
                for a in range(SCALE):
                    for b in range(SCALE):
                        X = ox + c*SCALE + b
                        Y = r*SCALE + a
                        if 0 <= X < img.width and 0 <= Y < img.height:
                            img.putpixel((X, Y), rgb)

    outp = Path(args.out)
    outp.mkdir(parents=True, exist_ok=True)
    img.save(outp / ("%s_down_0.png" % args.name))
    print("[sprite] -> %s/%s_down_0.png (%dx%d)" % (outp, args.name, img.width, img.height))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())