# -*- coding: utf-8 -*-
# rom_font_decode.py — @026000 字模表全量提取：106 字形点阵渲染 + x6 复制校验
# 用法: python tools/rom_font_decode.py <rom.nes> [out.txt]
import sys

ROM = sys.argv[1]
BASE = 0x26010   # 首行 0x26000~0x2600f 为上游数据尾（非字形）
N = 106          # 636 行 / 6
COPIES = 6

data = open(ROM, 'rb').read()
out = []
bad = []
glyphs = []
for i in range(N):
    rows = []
    for c in range(COPIES):
        off = BASE + (i * COPIES + c) * 16
        rows.append(data[off:off+8])
    if any(r != rows[0] for r in rows[1:]):
        bad.append(i)
    glyphs.append(rows[0])

def art(g):
    return [ ''.join('#' if (g[y] >> (7 - x)) & 1 else '.' for x in range(8)) for y in range(8) ]

out.append('x6 复制校验: ' + ('全部一致' if not bad else '异常组: ' + ','.join(map(str, bad))))
out.append('字形总数: %d' % N)
out.append('')
PER = 4
for start in range(0, N, PER):
    grp = glyphs[start:start+PER]
    arts = [art(g) for g in grp]
    head = ' | '.join('#%03d(0x%02x)' % (start + k, start + k) for k in range(len(grp)))
    out.append(head)
    for y in range(8):
        out.append(' | '.join(a[y] for a in arts))
    out.append('')
txt = NL = chr(10)
body = txt.join(out)
if len(sys.argv) > 2:
    open(sys.argv[2], 'w', encoding='utf-8').write(body)
    print('written', sys.argv[2], len(body), 'chars')
else:
    print(body)
