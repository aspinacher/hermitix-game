# -*- coding: utf-8 -*-
from PIL import Image
import os
D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
files=['AT_072_083.png','AT_084_095.png','AT_096_107.png','AT_108_119.png','AT_120_131.png','AT_132_143.png']
lines=[]
for f in files:
    base=int(f[3:6])
    im=Image.open(os.path.join(D,f)).convert('L')
    w,h=im.size; px=im.load(); cw=w/6.0; rh=h/2.0
    for r in range(2):
        for c in range(6):
            gid=base+r*6+c
            x0,x1=int(c*cw),int((c+1)*cw); y0,y1=int(r*rh),int((r+1)*rh)
            minx,miny,maxx,maxy=9999,9999,-1,-1
            for yy in range(y0,y1):
                for xx in range(x0,x1):
                    if px[xx,yy]<100:
                        if yy<y0+24 and xx<x0+58: continue
                        minx=min(minx,xx);maxx=max(maxx,xx);miny=min(miny,yy);maxy=max(maxy,yy)
            cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.LANCZOS)
            cp=cell.load()
            lines.append(f'--- {gid}')
            for yy in range(16):
                lines.append(''.join('#' if cp[xx,yy]<128 else '.' for xx in range(16)))
open(D+'/glyphs16_lz.txt','w',encoding='utf-8').write('\n'.join(lines))
print('ok')
