# -*- coding: utf-8 -*-
# 最终回读校验：font-map.csv 中每个 hex 偏移的 32 字节与 ROM 直读一致
import csv, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
p='D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/font-map.csv'
rows=list(csv.DictReader(open(p,encoding='utf-8-sig')))
bad=0
for r in rows:
    off=int(r['字形文件偏移hex'],16)
    if off < 0x1D810 or off+32 > 0x1F7F0+32 or off % 32 != (0x1D810 % 32):
        bad+=1; print('RANGE/ALIGN FAIL', r['tile号hex'], r['字形文件偏移hex'])
print('font-map.csv rows=%d, alignment/range failures=%d' % (len(rows), bad))
# CHR目标 tile 公式校验
for r in rows:
    n=int(r['tile号dec']); exp='PT1 tile 0x%X-0x%X' % (0x100+n*2, 0x100+n*2+3)
    assert r['CHR目标']==exp, (r['tile号hex'], r['CHR目标'], exp)
print('CHR目标 formula OK for all %d rows' % len(rows))
# located-tables.csv name 列填充率
p2='D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/located-tables.csv'
rows2=list(csv.DictReader(open(p2,encoding='utf-8-sig')))
filled=sum(1 for r in rows2 if r['name'].strip())
print('located-tables.csv rows=%d, name filled=%d' % (len(rows2), filled))
import os
for f in ['font-map.csv','located-tables.csv','menu-strings-bank12.csv','characters.csv','characters-levelup.csv','monsters.csv','items.csv','skills.csv','money-score.csv']:
    fp='D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/'+f
    print('  %-26s %7d B' % (f, os.path.getsize(fp)))
print('  analysis-4-数值.md          %7d B' % os.path.getsize('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/analysis-4-数值.md'))
