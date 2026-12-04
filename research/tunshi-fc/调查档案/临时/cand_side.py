# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont
import os, numpy as np, sys

D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
FONTS={'mingliub':'C:/Windows/Fonts/mingliub.ttc','simsun':'C:/Windows/Fonts/simsun.ttc','msjh':'C:/Windows/Fonts/msjh.ttc'}
ALL=[chr(cp) for cp in range(0x4E00,0x9FA6)]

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
    cell=im.crop((minx,miny,maxx+1,maxy+1)).resize((16,16),Image.LANCZOS)
    return (np.array(cell)<128).astype(np.uint8)

def render_bin(ch, fpath, size=16):
    try: f=ImageFont.truetype(fpath,size)
    except Exception: return None
    img=Image.new('L',(size*3,size*3),255)
    ImageDraw.Draw(img).text((size,size),ch,font=f,fill=0)
    a=np.array(img); ys,xs=np.where(a<128)
    if len(ys)==0: return None
    crop=Image.fromarray(a[ys.min():ys.max()+1, xs.min():xs.max()+1]).resize((16,16),Image.LANCZOS)
    return (np.array(crop)<128).astype(np.uint8)

# 预建池 (缓存脚本由外部 pickle 简化为每次重算, 字体小集合)
POOLS=[]
for fname,fp in FONTS.items():
    mats=[];chars=[]
    for ch in ALL:
        b=render_bin(ch,fp)
        if b is None: continue
        mats.append(b.ravel()); chars.append(ch)
    POOLS.append((np.array(mats,dtype=np.float32),chars,fname))

lo,hi=int(sys.argv[1]),int(sys.argv[2])
for gid in range(lo,hi+1):
    f='AT_%03d_%03d.png'%((gid//12)*12,(gid//12)*12+11)
    g=glyph_from_atlas(f,gid)
    gv=g.ravel().astype(np.float32)
    scores={}
    for M,chars,fname in POOLS:
        gi=gv.reshape(1,256)
        agree=(M==gv).mean(axis=1)
        inter=(M*gi).sum(axis=1); union=((M+gi)>0).sum(axis=1)
        iou=inter/np.maximum(union,1)
        sc=0.5*iou+0.5*agree
        for i in np.argsort(-sc)[:5]:
            ch=chars[i]
            scores.setdefault(ch,[]).append(float(sc[i]))
    top=sorted(scores.items(),key=lambda x:-np.mean(x[1]))[:5]
    # 并排打印
    cand_renders=[]
    for ch,_ in top:
        bb=render_bin(ch,'C:/Windows/Fonts/msjh.ttc')
        if bb is None: bb=render_bin(ch,'C:/Windows/Fonts/simsun.ttc')
        if bb is None: bb=np.zeros((16,16),dtype=np.uint8)
        cand_renders.append((ch,bb))
    hdr=[f'GLYPH {gid}']+[f'{ch} {np.mean(s[1]):.2f}' for ch,s in zip([c[0] for c in cand_renders],[t for t in top])]
    print('### | '+' | '.join(hdr))
    for r in range(16):
        rowg=''.join('#' if v else '.' for v in g[r])
        rc=[''.join('#' if v else '.' for v in bb[r]) for _,bb in cand_renders]
        print(rowg+' | '+' | '.join(rc))
    print()
