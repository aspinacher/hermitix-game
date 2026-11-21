# -*- coding: utf-8 -*-
# bank30_dump.py — 0x7afc6 邻域 1bpp 渲染（8B 行，滑动 1 字节偏移各一版）
import sys

rom = open(sys.argv[1], "rb").read()
C = 0x7afc6

def art(start, rows, stride=8):
    out = []
    for r in range(rows):
        b = rom[start + r*stride : start + r*stride + stride]
        out.append('%06x ' % (start + r*stride) + ''.join('#' if (byte >> (7 - x)) & 1 else '.' for byte in b for x in range(8)))
    return out

print('=== A: 0x7afc6 起，8B 步进（命中象限上下文）===')
print(chr(10).join(art(C - 0x40, 24)))
print('')
print('=== B: 0x7afc6 起，4B 步进（若行=左右 4+4 交错）===')
print(chr(10).join(art(C - 0x20, 12, 4)))
print('')
print('=== C: 0x7afc6 起，2B 步进 ===')
print(chr(10).join(art(C - 0x10, 8, 2)))
