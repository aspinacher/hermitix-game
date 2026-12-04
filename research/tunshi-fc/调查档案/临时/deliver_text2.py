# -*- coding: utf-8 -*-
"""story-segments.csv / scenario-runs.csv 生成（页36/37 已定位记录域）"""
import csv, io
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):(r['推测汉字'],r['汉字证据']) for r in fm}
CTRL=set(range(0xB0,0xBB))
PTR_LO=0x6DE10; PTR_HI=0x6DF10; BODY_LO=0x6E0F0; BODY_HI=0x6FD25
ptrs=[(prg[PTR_HI+i]<<8)|prg[PTR_LO+i] for i in range(256)]
body=prg[BODY_LO:BODY_HI+1]
recs=[]; start=0
for i,b in enumerate(body):
    if b==0xFF:
        if i-start+1>1: recs.append((BODY_LO+start, body[start:i+1]))
        start=i+1
starts={f:i for i,(f,bs) in enumerate(recs)}
# 指针 -> 记录序号
p2r={}
for i,p in enumerate(ptrs):
    fp=0x6E010+(p-0xA000)
    if fp in starts: p2r.setdefault(fp,[]).append(i)

def dec(bs):
    out=[]
    for b in bs:
        if b==0xFF: out.append('⏐')
        elif b in CTRL: out.append('<%02X>'%b)
        else: out.append(HZ.get(b,('□','U'))[0])
    return ''.join(out)

# ---- story-segments：段 = 连续 LONG + 紧随其后的 SHORT 控制记录 ----
segs=[]; i=0; N=len(recs)
while i<N:
    f,bs=recs[i]
    if bs[0] in CTRL: i+=1; continue
    j=i; longs=[i]
    while j+1<N and recs[j+1][1][0] not in CTRL:
        j+=1; longs.append(j)
    k=j+1; shorts=[]
    while k<N and recs[k][1][0] in CTRL:
        shorts.append(k); k+=1
    segs.append((longs,shorts)); i=k

# text-records.csv 已按 prg_offset 排序，需要其 text_idx 映射
tr=list(csv.DictReader(io.open(ROOT+'数据表/文本/text-records.csv',encoding='utf-8')))
off2idx={}
for r in tr:
    if r['source']=='PAGE36_37_RECORD': off2idx[int(r['prg_offset'],16)]=int(r['text_idx'])
recno2off={n:(f) for n,(f,bs) in enumerate(recs)}

with io.open(ROOT+'数据表/文本/story-segments.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['seg_idx','act','chapter','stage_run_id','text_records','summary',
                'bank','prg_offset','seg_type','long_records','short_control_records','glyph_ids','decoded_full','evidence'])
    for si,(longs,shorts) in enumerate(segs):
        f0,bs0=recs[longs[0]]
        allrec=longs+shorts
        idxs=[str(off2idx[recs[n][0]]) for n in allrec]
        gids=[]
        for n in longs:
            for b in recs[n][1][0:0x14]:
                if b not in CTRL and b!=0xFF: gids.append('%02X'%b)
        full=''.join(dec(recs[n][1][0x0E:]) for n in longs)
        ctl=' '.join('%02X'%recs[n][1][0] for n in shorts)
        summary=(full[:40]) + ('｜控制码:%s'%ctl if ctl else '')
        w.writerow([si,'UNRESOLVED','UNRESOLVED','UNRESOLVED',','.join(idxs),summary,
                    f0//0x4000,'0x%06X'%f0,'glyph-group+control' if shorts else 'glyph-group',
                    len(longs),len(shorts),' '.join(gids),full,
                    '页37 f%06X 起 FF 终止记录组；bank17 $9A5D/固定bank $C000 渲染链'%(f0)])
nseg=len(segs)

# ---- scenario-runs：256 项指针表 -> 记录 ----
with io.open(ROOT+'数据表/文本/scenario-runs.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['run_id','bank','page','ptr_cpu','prg_offset','date_ymd','chapter','stage_label','next_run','record_len','glyph_group','evidence'])
    for i,p in enumerate(ptrs):
        fp=0x6E010+(p-0xA000)
        rn=starts.get(fp)
        if rn is None:
            w.writerow([i,27,'36(ptr)/37(body)','$%04X'%p,'0x%06X'%fp,'UNRESOLVED','UNRESOLVED','(未落在 FF 记录起点)',
                        '','','','页36 $9E00/$9F00 指针项 %d = $%04X；落点 f%06X 不是 FF 记录起点'%(i,p,fp)])
            continue
        bs=recs[rn][1]
        gids=' '.join('%02X'%b for b in bs[0x0E:0x14] if b not in CTRL and b!=0xFF)
        nxt=''
        for j in range(i+1,256):
            fp2=0x6E010+(ptrs[j]-0xA000)
            if fp2 in starts and fp2>fp: nxt=str(j); break
        w.writerow([i,27,'36(ptr)/37(body)','$%04X'%p,'0x%06X'%fp,'UNRESOLVED','UNRESOLVED',
                    dec(bs[0x0E:])[:40],nxt,len(bs),gids,
                    '指针表页36 $9E00/$9F00 项 %d(f 0x6DE10+%d/0x6DF10+%d)；页37 记录 #%d'%(i,i,i,rn)])
print('story-segments segs=%d ; scenario-runs rows=256'%nseg)
