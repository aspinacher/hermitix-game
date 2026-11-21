# -*- coding: utf-8 -*-
# rom_cellgrid.py — framebuffer 8x8 cell 哈希网格 + @026000 表结构读取（v4 定谳第一遍）
import sys, hashlib
from PIL import Image

NL = chr(10)

def sym(i):
    if i < 26: return chr(ord('A') + i)
    if i < 52: return chr(ord('a') + i - 26)
    return '?'

def cellgrid(path):
    img = Image.open(path).convert("RGB")
    W, H = img.size
    sx, sy = max(1, W // 256), max(1, H // 240)
    px = img.load()
    hashes = {}
    grid = []
    for cy in range(30):
        row = []
        for cx in range(32):
            pix = []
            for yy in range(8):
                for xx in range(8):
                    r, g, b = px[cx*8*sx + xx*sx, cy*8*sy + yy*sy]
                    pix += [r//24, g//24, b//24]
            h = hashlib.md5(bytes(pix)).hexdigest()[:3]
            if h not in hashes:
                hashes[h] = sym(len(hashes))
            row.append(hashes[h])
        grid.append(row)
    return grid

def dump26000(rom_path, off):
    data = open(rom_path, 'rb').read()
    seg = data[off:off+16*40]
    lines = []
    for r in range(40):
        row = seg[r*16:(r+1)*16]
        lines.append('%06x ' % (off + r*16) + ' '.join('%02x' % b for b in row))
    return NL.join(lines)

if __name__ == '__main__':
    g1 = cellgrid(sys.argv[1])
    g2 = cellgrid(sys.argv[2])
    print('=== 宫殿帧 cell 网格（32x30，唯一 8x8 像素签名）===')
    for row in g1: print(''.join(row))
    dyn = []
    for cy in range(30):
        for cx in range(32):
            if g1[cy][cx] != g2[cy][cx]:
                dyn.append('%d,%d(%s)' % (cx, cy, g1[cy][cx]))
    print('=== 动态 cell（f0000 vs f0300 差异=精灵/对话框）===')
    print(' '.join(dyn))
    print('=== @026000 原始字节（文件偏移 0x26000，前 40 行 x 16B）===')
    print(dump26000(sys.argv[3], 0x26000))
