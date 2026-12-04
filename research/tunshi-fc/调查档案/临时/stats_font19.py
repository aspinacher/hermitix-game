# -*- coding: utf-8 -*-
import sys, glob, csv
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
BASE = pg(14,0x9800)              # file 0x1D810
KNOWN = {0x10:'请',0x11:'输',0x12:'?',0x13:'你',0x14:'的',0x15:'记',0x16:'录',0x17:'码'}
# duplicate detection
sig = {}
dups = []
for i in range(256):
    b = data[BASE+i*32:BASE+i*32+32]
    if b in sig: dups.append((i, sig[b]))
    else: sig[b] = i
print('duplicate glyphs:', [(hex(a),hex(b)) for a,b in dups])
# zero glyphs
zeros = [i for i in range(256) if data[BASE+i*32:BASE+i*32+32] == b'\x00'*32]
print('all-zero glyph slots:', [hex(i) for i in zeros])
rows = []
for i in range(256):
    f = BASE + i*32
    tile_base = 0x100 + i*2
    ch = KNOWN.get(i,'')
    if i == 0x12:
        ch = '未定'
    ev = 'O' if ch and ch!='未定' else ('U' if not ch else 'I')
    if ch == '未定': ev = 'I'
    if not ch: ev = ''
    rows.append(dict(
        tile号hex='0x%02X' % i, tile号dec=str(i),
        字形文件偏移hex='0x%X' % f, 字形文件偏移dec=str(f),
        字形字节数='32', 字形格式='2bpp-单平面(TL8+BL8+TR8+BR8, plane1=0)',
        CHR目标='PT1 tile 0x%X..0x%X' % (tile_base, tile_base+3),
        推测汉字=ch, 证据=ev,
        依据='锚点串 bank12 f0x31898 `10 11 12 13 14 15 16 17`=「请输入你的记录码」(O)；字形由 f0x%X 直读(I)' % f,
        备注='dup-of-0x%02X' % dups[0][1] if False else ''))
# mark duplicates / zero
for r in rows:
    i = int(r['tile号dec'])
    for a,b in dups:
        if i==a: r['备注'] = '与0x%02X 字形完全相同(重复表项)' % b
    if i in zeros: r['备注'] = '全零(未定义字形)'
out='D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/font-map.csv'
with open(out,'w',newline='',encoding='utf-8-sig') as fh:
    w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
    w.writeheader(); w.writerows(rows)
print('wrote', out, len(rows), 'rows')
