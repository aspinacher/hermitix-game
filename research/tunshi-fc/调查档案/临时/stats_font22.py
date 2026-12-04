# -*- coding: utf-8 -*-
import sys, glob, csv
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
BASE = 0x10 + 14*PGSZ + 0x1800     # f 0x1D810
KNOWN = {0x10:('请','O'),0x11:('输','O'),0x12:('未定','I'),0x13:('你','O'),
         0x14:('的','O'),0x15:('记','O'),0x16:('录','O'),0x17:('码','O')}
ANCHOR = 'bank12 f0x31898 `10 11 12 13 14 15 16 17`=「请输入你的记录码」(O)'
rows=[]
for i in range(256):
    f = BASE + i*32
    tile_base = 0x100 + i*2
    ch, ev = KNOWN.get(i, ('','U'))
    basis = ANCHOR if i in KNOWN else '字形数据已定位(f0x%X, 32B/1bpp)；汉字身份待 asset-extractor PNG tilesheet 回填' % f
    rows.append(dict(
        tile号hex='0x%02X' % i, tile号dec=str(i),
        字形文件偏移hex='0x%X' % f, 字形文件偏移dec=str(f),
        字形字节数='32',
        字形格式='1bpp×4瓦片(TL8,BL8,TR8,BR8; plane1 上传时填0)',
        CHR目标='PT1 tile 0x%X-0x%X' % (tile_base, tile_base+3),
        字形证据='O',
        推测汉字=ch, 汉字证据=ev, 依据=basis))
out='D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/font-map.csv'
with open(out,'w',newline='',encoding='utf-8-sig') as fh:
    w=csv.DictWriter(fh, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
print('wrote', out, len(rows), 'rows; base f 0x%X' % BASE)
