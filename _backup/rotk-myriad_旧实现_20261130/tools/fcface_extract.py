# -*- coding: utf-8 -*-
"""FcFace 头像提取：原版截图 → 48x48 4 色索引行（FcFace.cs 数据同源管线）。
用法: python tools/fcface_extract.py <src.png> <x> <y> [--cs]
输出: stdout=48 行字符串（'0'底 '1'白 '2'肤 '3'红）；--cs 时输出带缩进引号的 C# 行；
      stderr=四色像素计数（抄写保真锚点用）。
已知框位（orig_intro_3brothers.png 256x240）：liuBei(16,16) guanYu(192,96) zhangFei(16,176)。
"""
import sys
from PIL import Image

PAL = [(16, 16, 16), (248, 252, 248), (248, 212, 168), (248, 120, 120)]
SIZE = 48

def q(px):
    r, g, b = px[:3]
    best, bd = 0, 10 ** 9
    for i, (pr, pg, pb) in enumerate(PAL):
        d = (r - pr) ** 2 + (g - pg) ** 2 + (b - pb) ** 2
        if d < bd:
            bd, best = d, i
    return best

def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    cs = "--cs" in sys.argv
    src, x, y = args[0], int(args[1]), int(args[2])
    im = Image.open(src).convert("RGB")
    counts = [0, 0, 0, 0]
    for j in range(SIZE):
        row = ""
        for i in range(SIZE):
            k = q(im.getpixel((x + i, y + j)))
            row += str(k)
            counts[k] += 1
        print(f'            "{row}",' if cs else row)
    print(f"counts bg/white/skin/red = {counts[0]}/{counts[1]}/{counts[2]}/{counts[3]}", file=sys.stderr)

main()
