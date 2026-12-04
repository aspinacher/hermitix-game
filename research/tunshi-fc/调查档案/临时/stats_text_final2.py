# -*- coding: utf-8 -*-
# Deliverable v2: 数据表/文本/text-records.csv + text-control-codes.csv
import io,csv,collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
LO=0x6DE10; HI=0x6DF10; B37=0x6E010
START=0x6E0F0; END=0x6FD25
ptr=[(raw[HI+i]<<8)|raw[LO+i] for i in range(256)]
pf=[B37+(p-0xA000) for p in ptr]
recs=[]; off=START
while off<END:
    j=off
    while j<END and raw[j]!=0xFF: j+=1
    if j>=END: break
    recs.append((off,j)); off=j+1
pidx={p:i for i,p in enumerate(pf)}
G={0x10:'请',0x11:'输',0x12:'入',0x13:'你',0x14:'的',0x15:'记',0x16:'录',0x17:'码',
   0x18:'天',0x19:'地',0x1A:'二',0x1B:'诸',0x1C:'王',0x1D:'雨',0x1E:'秋',0x1F:'冬',
   0x20:'十',0x21:'月',0x22:'年',0x24:'六',0x25:'七',0x26:'八',0x27:'九',0x28:'五',
   0x29:'四',0x2A:'三',0x2C:'一',0x2E:'零',0x2F:'百',0x30:'千',0x31:'万',0x33:'司',
   0x35:'平',0x39:'江',0x3A:'湖',0x3B:'海',0x3C:'河',0x3D:'油',0x46:'英',0x47:'勇',
   0x4B:'报',0x4C:'情',0x4D:'宝',0x4E:'钱',0x4F:'刀',0x50:'剑',0x51:'枪',0x52:'棍',
   0x53:'棒',0x54:'箭',0x55:'弓',0x56:'弩',0x57:'戟',0x58:'斧',0x59:'钺',0x5A:'矛',
   0x5B:'盾',0x6C:'暗',0x6D:'器',0x6E:'手',0x71:'火',0x72:'药',0x76:'回',0x77:'复',
   0x78:'水',0x7D:'伏',0x7E:'兵',0x7F:'将',0x84:'酉',0x85:'醉'}
def dec(ids,blank='␀'):
    return ''.join((blank if i==0 else G.get(i,'□')) for i in ids)
rows=[]
for a,b in recs:
    d=raw[a:b+1]; L=len(d); pi=pidx.get(a,-1)
    cp=('%04X'%ptr[pi]) if pi>=0 else ''
    if L>=21:
        hdr=d[:14]; s=list(d[14:20]); tail=d[20:]           # 6 glyph slots + tail(+FF)
        tg=[x for x in tail[:-1] if x not in (0,)]
        rows.append(dict(rec_index=pi, file_offset='%06X'%a, cpu_ptr=cp, length=L, rtype='LONG',
            header=' '.join('%02X'%x for x in hdr),
            glyph_ids=','.join('%02X'%x for x in s),
            decoded_text=dec(s),
            tail_hex=' '.join('%02X'%x for x in tail),
            tail_glyph_ids=','.join('%02X'%x for x in tg),
            raw=' '.join('%02X'%x for x in d)))
    else:
        s=list(d[:-1])
        rows.append(dict(rec_index=pi, file_offset='%06X'%a, cpu_ptr=cp, length=L, rtype='SHORT',
            header='', glyph_ids=','.join('%02X'%x for x in s), decoded_text=dec(s),
            tail_hex='FF', tail_glyph_ids='', raw=' '.join('%02X'%x for x in d)))
with io.open('数据表/文本/text-records.csv','w',encoding='utf-8',newline='') as f:
    w=csv.DictWriter(f,fieldnames=['rec_index','file_offset','cpu_ptr','length','rtype','header','glyph_ids','decoded_text','tail_hex','tail_glyph_ids','raw'])
    w.writeheader(); w.writerows(rows)
print('rows',len(rows),'LONG',sum(1 for r in rows if r['rtype']=='LONG'),'SHORT',sum(1 for r in rows if r['rtype']=='SHORT'))
allg=collections.Counter()
for r in rows:
    for g in r['glyph_ids'].split(','):
        if g: allg[int(g,16)]+=1
    for g in r['tail_glyph_ids'].split(','):
        if g: allg[int(g,16)]+=1
print('distinct glyph values used:',len(allg),'of 256')
print('glyph values <0x20 appearing as string data:',sorted('%02X'%k for k,v in allg.items() if k<0x20 and v>0))
print('glyph values >=0xF0:',sorted('%02X'%k for k,v in allg.items() if k>=0xF0))
cc=collections.Counter(); pl=collections.defaultdict(collections.Counter)
for r in rows:
    if r['rtype']=='SHORT':
        op=int(r['raw'].split()[0],16)
        if 0xB0<=op<=0xBF: cc[op]+=1; pl[op][r['length']]+=1
        else: cc['OTHER_%02X'%op]+=1; pl['OTHER_%02X'%op][r['length']]+=1
with io.open('数据表/文本/text-control-codes.csv','w',encoding='utf-8',newline='') as f:
    w=csv.writer(f); w.writerow(['code','kind','occurrences','observed_lengths','note'])
    for k,v in sorted(cc.items(), key=lambda x: str(x[0])):
        if isinstance(k,str): w.writerow([k,'non-catalog SHORT record',v,dict(pl[k]),'not in $B0-$BF band; raw glyph string record'])
        else: w.writerow(['%02X'%k,'control/opcode record',v,dict(pl[k]),'first byte of SHORT record; 1-3 param bytes + FF; 11 distinct codes observed'])
print('shorts by first byte:',sorted((k if isinstance(k,str) else '%02X'%k,v) for k,v in cc.items()))
