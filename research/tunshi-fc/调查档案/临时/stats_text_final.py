# -*- coding: utf-8 -*-
# Deliverable: 数据表/文本/text-records.csv + text-control-codes.csv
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

# glyph map: verified by bitmap reading (O) ; '?' = unverified
G={0x10:'请',0x11:'输',0x12:'入',0x13:'你',0x14:'的',0x15:'记',0x16:'录',0x17:'码',
   0x18:'天',0x19:'地',0x1A:'二',0x1B:'诸',0x1C:'王',0x1D:'雨',0x1E:'秋',0x1F:'冬',
   0x20:'十',0x21:'月',0x22:'年',0x24:'六',0x25:'七',0x26:'八',0x27:'九',0x28:'五',
   0x29:'四',0x2A:'三',0x2C:'一',0x2E:'零',0x2F:'百',0x30:'千',0x31:'万',0x33:'司',
   0x35:'平',0x39:'江',0x3A:'湖',0x3B:'海',0x3C:'河',0x3D:'油',0x46:'英',0x47:'勇',
   0x4B:'报',0x4C:'情',0x4D:'宝',0x4E:'钱',0x4F:'刀',0x50:'剑',0x51:'枪',0x52:'棍',
   0x53:'棒',0x54:'箭',0x55:'弓',0x56:'弩',0x57:'戟',0x58:'斧',0x59:'钺',0x5A:'矛',
   0x5B:'盾',0x6C:'暗',0x6D:'器',0x6E:'手',0x71:'火',0x72:'药',0x76:'回',0x77:'复',
   0x78:'水',0x7D:'伏',0x7E:'兵',0x7F:'将',0x84:'酉',0x85:'醉',0x8B:'?',0x8C:'?',
   0x8D:'?',0x96:'?',0x98:'?',0x99:'?',0x9A:'?',0x9C:'?',0x9D:'?',0x9E:'?',0xA2:'?',
   0xA3:'?',0xA4:'?'}
def dec(ids):
    out=''
    for i in ids:
        if i==0x00: out+='␀'; continue
        out+=G.get(i,'□')
    return out

rows=[]
for a,b in recs:
    d=raw[a:b+1]; L=len(d)
    pi=pidx.get(a,-1)
    if L in (25,21,27,32,33,31,28,30,26):
        hdr=d[:14]; s=d[14:21]; tail=d[21:25] if L>=25 else d[21:]
        ids=[x for x in s]
        # trim trailing 0x00 (blank) but keep interior
        ids2=list(ids)
        while ids2 and ids2[-1]==0x00: ids2.pop()
        rows.append(dict(rec_index=pi, file_offset='%06X'%a, cpu_ptr='%04X'%ptr[pi] if pi>=0 else '',
                         length=L, rtype='WORD', header=' '.join('%02X'%x for x in hdr),
                         glyph_ids=','.join('%02X'%x for x in ids2),
                         decoded_text=dec(ids2),
                         tail=' '.join('%02X'%x for x in tail), raw=' '.join('%02X'%x for x in d)))
    else:
        rows.append(dict(rec_index=pi, file_offset='%06X'%a, cpu_ptr='%04X'%ptr[pi] if pi>=0 else '',
                         length=L, rtype='SHORT', header=' '.join('%02X'%x for x in d[:1]),
                         glyph_ids=','.join('%02X'%x for x in d[1:-1]),
                         decoded_text=dec(list(d[1:-1])),
                         tail='', raw=' '.join('%02X'%x for x in d)))
with io.open('数据表/文本/text-records.csv','w',encoding='utf-8',newline='') as f:
    w=csv.DictWriter(f,fieldnames=['rec_index','file_offset','cpu_ptr','length','rtype','header','glyph_ids','decoded_text','tail','raw'])
    w.writeheader(); w.writerows(rows)
print('text-records.csv rows =',len(rows))
print('  WORD =',sum(1 for r in rows if r['rtype']=='WORD'),' SHORT =',sum(1 for r in rows if r['rtype']=='SHORT'))
print('  with pointer index =',sum(1 for r in rows if r['rec_index']>=0))
# control codes
cc=collections.Counter()
param=collections.defaultdict(collections.Counter)
for r in rows:
    if r['rtype']=='SHORT':
        op=int(r['raw'].split()[0],16); cc[op]+=1
        param[op][r['length']]+=1
    else:
        for g in r['glyph_ids'].split(','):
            if g=='' : continue
            v=int(g,16)
            if v<0x20 or v>=0xF0: cc['glyph_%02X'%v]+=1
with io.open('数据表/文本/text-control-codes.csv','w',encoding='utf-8',newline='') as f:
    w=csv.writer(f); w.writerow(['code','kind','occurrences','observed_lengths','note'])
    for k,v in sorted(cc.items(), key=lambda x:str(x[0])):
        if isinstance(k,int):
            w.writerow(['%02X'%k,'short-record opcode',v,dict(param[k]),'first byte of SHORT record (file-offset stream); followed by 1-3 param bytes + FF'])
        else:
            w.writerow([k,'glyph value in WORD record string field',v,'','below 0x20 / at-or-above 0xF0 inside the 7-slot glyph field'])
print('control codes rows =',len(cc))
print(sorted(('%02X'%k,v) for k,v in cc.items() if isinstance(k,int)))
