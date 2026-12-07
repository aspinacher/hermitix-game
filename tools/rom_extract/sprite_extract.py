#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""sprite_extract.py v4 -- 8x8 sprite 模式，角色 = 2x2 或 2x4 个 sprite

实证（CL-211）：
  本作是 **8x8 sprite 模式**（不是 8x16）
  证据: y=75/83 两行 tile 不同（0x5E/0x5F）且 attr=0x40，是 8x8 上下半

  角色 sprite 数量不固定:
    - 站立/对话角色 = 4 个 sprite (2x2) = 16x16
    - 全身角色 = 8 个 sprite (2x4) = 16x32
  判定方法: 同 x 列内 y 连续的 sprite 组

用法:
  python sprite_extract.py --capture <dir> --out <dir> --name <id> [--x 160] [--y 107]
  不给 x/y 时列出所有角色候选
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
    txt = Path(p).read_text(encoding="utf-8-sig")
    vals = [int(x.strip(), 16) for x in txt.split(",") if x.strip()]
    return [[vals[i*4 + c] & 0x3F for c in range(4)] for i in range(len(vals)//4)]


def load_oam(p):
    d = Path(p).read_bytes()
    return [(d[i*4], d[i*4+1], d[i*4+2], d[i*4+3]) for i in range(len(d)//4)]


def valid_sprs(oam):
    return [(y, tile, attr, x) for (y, tile, attr, x) in oam if y < 240 and tile != 0xFF]


def group_by_x(sprs):
    """按 x 列分组，同列内按 y 排序"""
    cols = {}
    for s in sprs:
        cols.setdefault(s[3], []).append(s)
    for x in cols:
        cols[x].sort(key=lambda s: s[0])
    return cols


def find_char_at(sprs, x, y):
    """找以 (x, y) 为左上角的角色：同 x 列内 y 连续、且相邻 x+8 列也有"""
    cols = group_by_x(sprs)
    if x not in cols:
        return None
    left = [s for s in cols[x] if s[0] >= y]
    if x + 8 not in cols:
        return None
    right = [s for s in cols[x + 8] if s[0] >= y]
    n = min(len(left), len(right))
    if n == 0:
        return None
    out = []
    for i in range(n):
        if left[i][0] != right[i][0]:
            break
        out.append(left[i])
        out.append(right[i])
    return out if out else None


def render_char(chr_tiles, pal, sprs, scale):
    minx = min(s[3] for s in sprs)
    miny = min(s[0] for s in sprs)
    maxx = max(s[3] for s in sprs) + 8
    maxy = max(s[0] for s in sprs) + 8
    W, H = maxx - minx, maxy - miny
    img = Image.new("RGBA", (W * scale, H * scale), (0, 0, 0, 0))
    for (y, tile, attr, x) in sprs:
        if tile >= len(chr_tiles):
            continue
        pg = attr & 0x03
        colors = pal[pg] if pg < len(pal) else pal[0]
        t = chr_tiles[tile]
        for r in range(8):
            for c in range(8):
                pi = t[r][c]
                if pi == 0:
                    continue
                nes = colors[pi] if pi < len(colors) else 0
                rgb = NES_PAL[nes] if nes < len(NES_PAL) else (0, 0, 0)
                cc = (7-c) if (attr & 0x40) else c
                rr = (7-r) if (attr & 0x80) else r
                X = ((x - minx) + cc) * scale
                Y = ((y - miny) + rr) * scale
                for a in range(scale):
                    for b in range(scale):
                        if 0 <= X+b < img.width and 0 <= Y+a < img.height:
                            img.putpixel((X+b, Y+a), rgb)
    return img, (minx, miny, W, H)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--capture", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--name", default="")
    ap.add_argument("--x", type=int, default=-1)
    ap.add_argument("--y", type=int, default=-1)
    ap.add_argument("--scale", type=int, default=8)
    ap.add_argument("--list", action="store_true")
    args = ap.parse_args()

    cdir = Path(args.capture)
    chr_tiles = load_chr(cdir / "chr.bin")
    pal = load_pal(cdir / "pal.txt")
    sprs = valid_sprs(load_oam(cdir / "oam.bin"))
    print("[sprite] chr=%d tiles, %d sprites" % (len(chr_tiles), len(sprs)))

    cols = group_by_x(sprs)
    xs = sorted(cols)
    print("[sprite] x 列: %s" % xs)

    if args.list or args.x < 0:
        print("[sprite] 角色候选（x 列对）:")
        for i in range(0, len(xs) - 1):
            x = xs[i]
            if xs[i+1] != x + 8:
                continue
            left = cols[x]
            right = cols[x + 8]
            n = min(len(left), len(right))
            print("  x=%d: %d 行 y=%s" % (x, n, [s[0] for s in left]))
        return 0

    char = find_char_at(sprs, args.x, args.y if args.y >= 0 else 0)
    if not char:
        print("[sprite] 未找到角色 @ x=%d y=%d" % (args.x, args.y))
        return 1
    img, box = render_char(chr_tiles, pal, char, args.scale)
    print("[sprite] 角色: %d sprites, box=%s" % (len(char), box))

    outp = Path(args.out)
    outp.mkdir(parents=True, exist_ok=True)
    nm = args.name or ("x%d_y%d" % (args.x, args.y))
    img.save(outp / ("%s.png" % nm))
    print("[sprite] -> %s/%s.png (%dx%d)" % (outp, nm, img.width, img.height))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())