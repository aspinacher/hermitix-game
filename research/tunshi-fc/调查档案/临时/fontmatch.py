# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont
import os, numpy as np

D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
FONTS={
 'mingliub':'C:/Windows/Fonts/mingliub.ttc',
 'simsun':'C:/Windows/Fonts/simsun.ttc',
 'msjh':'C:/Windows/Fonts/msjh.ttc',
 'simhei':'C:/Windows/Fonts/simhei.ttf',
 'simfang':'C:/Windows/Fonts/simfang.ttf',
 'simkai':'C:/Windows/Fonts/simkai.ttf',
 'msgothic':'C:/Windows/Fonts/msgothic.ttc',
}

def glyph_from_atlas(f, gid):
    base=int(f[3:6]); r=(gid-base)//6; c=(gid-base)%6
    im=Image.open(os.path.join(D,f)).convert('L')
    w,h=im.size; px=im.load(); cw=w/6.0; rh=h/2.0
    x0,x1=int(c*cw),int((c+1)*cw); y0,y1=int(r*rh),int((r+1)*rh)
    minx,miny,maxx,maxy=9999,9999,-1,-1
    for yy in range(y0,y1):
        for xx in range(x0,x1):
            if px[xx,yy]<100:
                if yy<y0+24 and xx<x0+58: continue
                minx=min(minx,xx);maxx=max(maxx,xx);miny=min(miny,yy);maxy=max(maxy,yy)
    cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.NEAREST)
    a=np.array(cell)
    return (a<128).astype(np.uint8)

def render(ch, fpath, size=16):
    try:
        f=ImageFont.truetype(fpath,size)
    except Exception as e:
        return None
    img=Image.new('L',(size*3,size*3),255)
    d=ImageDraw.Draw(img)
    d.text((size,size),ch,font=f,fill=0)
    a=np.array(img)
    ys,xs=np.where(a<128)
    if len(ys)==0: return None
    crop=img.crop((xs.min(),ys.min(),xs.max()+1,ys.max()+1)).resize((16,16),Image.NEAREST)
    return (np.array(crop)<128).astype(np.uint8)

def score(a,b):
    return float((a==b).mean())

# 锚点测试
anchors={0:'劉',1:'備',2:'關',3:'羽',4:'張',5:'飛',48:'老',49:'黃',50:'蓋',51:'袁',52:'紹',53:'謀'}
bitmaps={}
for gid,ch in anchors.items():
    f='AT_%03d_%03d.png'%((gid//12)*12,(gid//12)*12+11)
    b=glyph_from_atlas(f,gid)
    bitmaps[gid]=(ch,b)

print('=== 锚点：各字体渲染模板 vs 图鉴位图 的匹配率（1.0=完全一致）===')
for fname,fp in FONTS.items():
    for size in [16,18,20,24]:
        tot=[]
        for gid,(ch,b) in sorted(bitmaps.items()):
            t=render(ch,fp,size)
            if t is None: continue
            tot.append(score(b,t))
        if tot:
            print(f'{fname:10s} size={size:2d}  mean={np.mean(tot):.3f} min={np.min(tot):.3f} per-char={" ".join(f"{v:.2f}" for v in tot)}')
