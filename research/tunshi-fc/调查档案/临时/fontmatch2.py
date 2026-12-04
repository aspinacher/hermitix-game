# -*- coding: utf-8 -*-
from PIL import Image, ImageDraw, ImageFont
import os, numpy as np, sys, pickle

D='D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时'
FONTS={'mingliub':'C:/Windows/Fonts/mingliub.ttc','simsun':'C:/Windows/Fonts/simsun.ttc',
 'msjh':'C:/Windows/Fonts/msjh.ttc','simfang':'C:/Windows/Fonts/simfang.ttf','msgothic':'C:/Windows/Fonts/msgothic.ttc'}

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
    return (np.array(cell)<128).astype(np.uint8)

def render_bin(ch, fpath, size=16):
    try: f=ImageFont.truetype(fpath,size)
    except Exception: return None
    img=Image.new('L',(size*3,size*3),255)
    ImageDraw.Draw(img).text((size,size),ch,font=f,fill=0)
    a=np.array(img); ys,xs=np.where(a<128)
    if len(ys)==0: return None
    crop=Image.fromarray(a[ys.min():ys.max()+1, xs.min():xs.max()+1]).resize((16,16),Image.NEAREST)
    return (np.array(crop)<128).astype(np.uint8)

# 候选池: 常用 CJK (U+4E00-9FFF) 全扫
POOL=[]
for cp in range(0x4E00,0xA000):
    if 0x4E00<=cp<0x9FA6: POOL.append(chr(cp))
anchors={0:'劉',1:'備',2:'關',3:'羽',4:'張',5:'飛',48:'老',49:'黃',50:'蓋',51:'袁',52:'紹',53:'謀'}

for fname,fp in FONTS.items():
    # 渲染池
    mats=[];chars=[]
    f=ImageFont.truetype(fp,16)
    img=Image.new('L',(64,64),255); dr=ImageDraw.Draw(img)
    for ch in POOL:
        img.paste(255,(0,0,64,64))
        dr.text((8,8),ch,font=f,fill=0)
        a=np.array(img); ys,xs=np.where(a<128)
        if len(ys)==0: continue
        crop=Image.fromarray(a[ys.min():ys.max()+1,xs.min():xs.max()+1]).resize((16,16),Image.NEAREST)
        b=(np.array(crop)<128).astype(np.uint8)
        mats.append(b.ravel()); chars.append(ch)
    M=np.array(mats,dtype=np.float32)  # (N,256)
    print(f'== {fname}: pool={len(chars)}')
    ranks=[]
    for gid,ch in sorted(anchors.items()):
        f_atlas='AT_%03d_%03d.png'%((gid//12)*12,(gid//12)*12+11)
        g=glyph_from_atlas(f_atlas,gid).ravel().astype(np.float32)
        agree=(M==g).mean(axis=1)
        gi=g.reshape(1,256); inter=(M*gi).sum(axis=1); union=((M+gi)>0).sum(axis=1)
        iou=inter/np.maximum(union,1)
        r_iou=list(iou).index(max(iou)) if chars.index(ch)>=0 else -1
        # 正确字的名次
        try:
            ci=chars.index(ch)
            order_iou=np.argsort(-iou); rank_iou=int(np.where(order_iou==ci)[0][0])+1
            order_ag=np.argsort(-agree); rank_ag=int(np.where(order_ag==ci)[0][0])+1
        except ValueError:
            rank_iou=rank_ag=-1
        ranks.append((ch,rank_iou,rank_ag,iou.max(),float(iou[chars.index(ch)]) if rank_iou>0 else 0))
        top=[chars[i] for i in np.argsort(-iou)[:4]]
        print(f'  anc {gid} {ch}: IoU-rank={rank_iou} agree-rank={rank_ag} iou_correct={ranks[-1][4]:.3f} top4={"".join(top)}')
    print('  summary ranks IoU:',[r[1] for r in ranks])
