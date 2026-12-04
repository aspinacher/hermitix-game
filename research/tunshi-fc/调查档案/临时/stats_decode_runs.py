# -*- coding: utf-8 -*-
# 用 font-map.csv 把 text-runs.csv 的 3469 条 PRG 游程全部解码，输出可 grep 的文本
import csv, io
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):(r['推测汉字'],r['汉字证据']) for r in fm}
rows=list(csv.DictReader(io.open(ROOT+'数据表/text-runs.csv',encoding='utf-8-sig')))
out=io.open(ROOT+'调查档案/临时/text-runs-decoded.txt','w',encoding='utf-8')
n_ascii=0
for i,r in enumerate(rows):
    f=int(r['file_off'],16); ln=int(r['length'])
    seg=prg[f:f+ln]
    s=''.join(HZ.get(b,('?%02X'%b,'U'))[0] for b in seg)
    out.write('%05d f%06X b%02d+%04X L%3d %s\n'%(i,f,f//0x4000,f%0x4000,ln,s))
out.close()
print('decoded',len(rows),'runs -> 调查档案/临时/text-runs-decoded.txt')
