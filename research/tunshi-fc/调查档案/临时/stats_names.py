# -*- coding: utf-8 -*-
import csv, io
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):r['推测汉字'] for r in fm}
def find(pat, name):
    res=[]; i=0
    while True:
        k=prg.find(pat,i)
        if k<0: break
        res.append(k); i=k+1
    print('%-12s %s  hits=%d' % (name, pat.hex(), len(res)))
    for k in res[:12]:
        lo=max(0,k-8); hi=min(len(prg),k+len(pat)+16)
        seg=prg[lo:hi]
        print('   f%06X b%02d+%04X  ctx=%s | dec=%s' % (k, k//0x4000, k%0x4000,
              seg.hex(' '), ''.join(HZ.get(b,'?') if b!=0xFF else '|' for b in seg)))
find(bytes([0,1]),'liubei')
find(bytes([23,24,25]),'zhugeliang')
find(bytes([2,3]),'guanyu')
find(bytes([4,5]),'zhangfei')
find(bytes([15]),'wei?')
