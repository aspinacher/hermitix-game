# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw
import os
D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
OUT=D+'/big'
os.makedirs(OUT,exist_ok=True)
files=['AT_072_083.png','AT_084_095.png','AT_096_107.png','AT_108_119.png','AT_120_131.png','AT_132_143.png']
S=16  # 每像素 16 屏幕像素
for f in files:
    base=int(f[3:6])
    im=Image.open(os.path.join(D,f)).convert('L')
    w,h=im.size; px=im.load(); cw=w/6.0; rh=h/2.0
    # 目标: 6列 x 2行, 每格 16*S=256 宽, 编号画上方
    cwP, chP = 16*S+8, 16*S+30
    canvas=Image.new('RGB',(cwP*6,chP*2),(230,230,230))
    dr=ImageDraw.Draw(canvas)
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
            cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.NEAREST)
            cp=cell.load()
            ox,oy=c*cwP+4, r*chP+26
            for yy in range(16):
                for xx in range(16):
                    dr.rectangle([ox+xx*S,oy+yy*S,ox+xx*S+S-1,oy+yy*S+S-1], fill=(0,0,0) if cp[xx,yy]<128 else (255,255,255))
            dr.text((ox+2,oy-22), str(gid), fill=(180,0,0))
    canvas.save(os.path.join(OUT,f.replace('.png','_big.png')))
    print('saved',f)
