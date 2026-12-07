#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""sprite_extract.py -- 从 ROM 采集帧 OAM + CHR 渲染真实角色 sprite（零手绘）

NES 角色 = 2x2 个 8x8 sprite 组成 16x16 像素:
    (x, y)     (x+8, y)      <- tile0, tile1
    (x, y+8)   (x+8, y+8)    <- tile2, tile3
OAM 每项 4 字节: y, tile, attr, x
  attr bit0-1 = palette group
  attr bit6   = 水平翻转
  attr bit7   = 垂直翻转

用法:
  python sprite_extract.py --capture .tmp/mesen_out/cityboth/s1 \
      --out rotk-myriad/assets/bodies --name zhangFei --base-tile 0x58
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
    """pal.txt 是文本 CSV（逗号分隔十六进制），不是二进制。共 32 项 = 8 组 x 4 色。"""
    txt = Path(p).read_text(encoding="utf-8-sig")
    vals = [int(x.strip(), 16) for x in txt.split(",") if x.strip()]
    groups = []
    for g in range(len(vals) // 4):
        groups.append([vals[g * 4 + c] & 0x3F for c in range(4)])
    return groups


def load_oam(p):
    d = Path(p).read_bytes()
    return [(d[i*4], d[i*4+1], d[i*4+2], d[i*4+3]) for i in range(len(d) // 4)]


def find_group(oam, base_tile):
    """找 base_tile 及其 +2 的 4 个 sprite，返回 [(dy, dx, tile, attr)] 归一化到 16x16"""
    hits = [s for s in oam if s[0] < 240 and s[1] in (base_tile, base_tile + 1,
                                                     base_tile + 2, base_tile + 3)]
    if len(hits) < 4:
        return None
    min_y = min(s[0] for s in hits)
    min_x = min(s[3] for s in hits)
    out = []
    for (y, tile, attr, x) in hits:
        out.append((y - min_y, x - min_x, tile, attr))
    return out


def render(chr_tiles, pal, group, scale):
    """渲染 16x16 像素的 sprite 组"""
    img = Image.new("RGBA", (16 * scale, 16 * scale), (0, 0, 0, 0))
    for (dy, dx, tile, attr) in group:
        if tile >= len(chr_tiles):
            continue
        pg = attr & 0x03
        fh = bool(attr & 0x40)
        fv = bool(attr & 0x80)
        cols = pal[pg]
        t = chr_tiles[tile]
        for r in range(8):
            for c in range(8):
                pi = t[r][c]
                if pi == 0:
                    continue
                nes = cols[pi]
                rgb = NES_PAL[nes] if nes < len(NES_PAL) else (0, 0, 0)
                rr = (7 - r) if fv else r
                cc = (7 - c) if fh else c
                px = (dx + cc) * scale
                py = (dy + rr) * scale
                for a in range(scale):
                    for b in range(scale):
                        img.putpixel((px + b, py + a), rgb)
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--capture", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--name", required=True)
    ap.add_argument("--base-tile", required=True, help="组内最小 tile 编号 (可 0x 前缀)")
    ap.add_argument("--scale", type=int, default=9)
    args = ap.parse_args()

    bt = int(args.base_tile, 16) if "0x" in args.base_tile else int(args.base_tile)
    cdir = Path(args.capture)
    chr_tiles = load_chr(cdir / "chr.bin")
    pal = load_pal(cdir / "pal.txt")
    oam = load_oam(cdir / "oam.bin")
    print("[sprite] chr=%d tiles, base_tile=0x%02X" % (len(chr_tiles), bt))

    group = find_group(oam, bt)
    if group is None:
        print("[sprite] 未找到 tile 0x%02X 的 sprite 组" % bt)
        return 1
    print("[sprite] 组内 %d 个 sprite: %s" % (len(group),
          ", ".join("0x%02X" % g[2] for g in group)))

    img = render(chr_tiles, pal, group, args.scale)
    outp = Path(args.out)
    outp.mkdir(parents=True, exist_ok=True)
    img.save(outp / ("%s_down_0.png" % args.name))
    print("[sprite] -> %s/%s_down_0.png (%dx%d)" % (outp, args.name, img.width, img.height))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())