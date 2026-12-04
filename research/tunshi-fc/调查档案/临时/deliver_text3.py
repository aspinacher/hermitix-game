# -*- coding: utf-8 -*-
"""页36/37 记录域 **修正模型** 重生成：
页36 $9E00/$9F00 = 256 项指针表(LE u16) -> 页37 约 225 条 ~29-30B 记录
每条 = [8B 字形串A][FF][3-4B <Bx>控制码+1-3字形][FF][~16B 参数+2-4字形尾串]
"""
import csv, io, collections
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):(r['推测汉字'],r['汉字证据']) for r in fm}
CTRL=set(range(0xB0,0xBB))
PTR_LO=0x6DE10; PTR_HI=0x6DF10
ptrs=[(prg[PTR_HI+i]<<8)|prg[PTR_LO+i] for i in range(256)]
def f_of(p): return 0x6E010+(p-0xA000)
def dec(bs):
    out=[]
    for b in bs:
        if b==0xFF: out.append('⏐')
        elif b in CTRL: out.append('<%02X>'%b)
        else: out.append(HZ.get(b,('□','U'))[0])
    return ''.join(out)

# 记录 = 相邻指针差切分
recs=[]
for i,p in enumerate(ptrs):
    q=ptrs[i+1] if i+1<256 else p
    ln=q-p
    if ln<=0 or ln>40: ln=30
    recs.append((i,p,f_of(p),ln,prg[f_of(p):f_of(p)+ln]))

# ---- scenario-runs.csv：256 指针项 -> 记录 ----
with io.open(ROOT+'数据表/文本/scenario-runs.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['run_id','bank','page','ptr_cpu','prg_offset','record_len','date_ymd','chapter','stage_label','next_run',
                'stringA_hex','stringA_decoded','ctrl_part_hex','ctrl_part_decoded','tail_hex','tail_decoded','evidence'])
    for (i,p,f,ln,bs) in recs:
        # 切 FF
        parts=[];cur=[]
        for b in bs:
            if b==0xFF: parts.append(cur); cur=[]
            else: cur.append(b)
        if cur: parts.append(cur)
        A=parts[0] if len(parts)>0 else []
        C=parts[1] if len(parts)>1 else []
        T=parts[2] if len(parts)>2 else []
        nxt=str(recs[i+1][0]) if i+1<len(recs) and recs[i+1][1]-p in (0x1C,0x1D,0x1E,0x1F,0x20) else ''
        w.writerow([i,27,'36(ptr table $9E00/$9F00) / 37(body)','$%04X'%p,'0x%06X'%f,ln,
            'UNRESOLVED','UNRESOLVED',dec(A)+(('｜'+dec(C)) if C else ''),nxt,
            ' '.join('%02X'%b for b in A),dec(A),
            ' '.join('%02X'%b for b in C),dec(C),
            ' '.join('%02X'%b for b in T),dec(T),
            '页36 $9E00(f 0x6DE10+%d)+$9F00(f 0x6DF10+%d) 指针对 → 页37 记录'%(i,i)])
print('scenario-runs.csv 256 rows')

# ---- text-records.csv（追加修正后的记录域；保留 PRG 高字节游程） ----
tr=list(csv.DictReader(io.open(ROOT+'数据表/文本/text-records.csv',encoding='utf-8')))
tr=[r for r in tr if r['source']!='PAGE36_37_RECORD']     # 删掉旧(错)模型
newrows=[]
for (i,p,f,ln,bs) in recs:
    parts=[];cur=[]
    for b in bs:
        if b==0xFF: parts.append(cur); cur=[]
        else: cur.append(b)
    if cur: parts.append(cur)
    A=parts[0] if parts else []
    C=parts[1] if len(parts)>1 else []
    T=parts[2] if len(parts)>2 else []
    note='页36指针项%d→页37记录; 布局=[8B字形串A][FF][3-4B <Bx>控制码+1-3字形][FF][%dB 参数+尾串]; 记录长%d'%(i,len(T),ln)
    newrows.append(dict(bank=27,prg_offset=f,seg_ptr_cpu='$%04X'%p,
        raw_hex=' '.join('%02X'%b for b in bs[:16]),
        decoded=dec(bs),note=note,source='PAGE36_37_RECORD',length=ln,rtype='RECORD(30B)'))
for r in tr:
    newrows.append(dict(bank=int(r['bank']),prg_offset=int(r['prg_offset'],16),seg_ptr_cpu=r['seg_ptr_cpu'],
        raw_hex=r['raw_hex'],decoded=r['decoded_hanzi_text'],note=r['encoding_note'],
        source=r['source'],length=int(r['length']),rtype=r['rtype']))
newrows.sort(key=lambda r:(r['prg_offset'],r['source']))
with io.open(ROOT+'数据表/文本/text-records.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['text_idx','bank','prg_offset','seg_ptr_cpu','raw_hex','decoded_hanzi_text','encoding_note','source','length','rtype'])
    for i,r in enumerate(newrows):
        w.writerow([i,r['bank'],'0x%06X'%r['prg_offset'],r['seg_ptr_cpu'],r['raw_hex'],r['decoded'],r['note'],r['source'],r['length'],r['rtype']])
print('text-records.csv rows=%d'%len(newrows))

# ---- story-segments.csv：按"字符串A 前4字名字片段"聚类不成立；改为 每条记录=一段，说明其结构 ----
with io.open(ROOT+'数据表/文本/story-segments.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['seg_idx','act','chapter','stage_run_id','text_records','summary','bank','prg_offset',
                'seg_type','stringA','ctrl_part','tail','control_code','evidence'])
    off2idx={}
    for k,r in enumerate(newrows):
        if r['source']=='PAGE36_37_RECORD': off2idx['0x%06X'%r['prg_offset']]=k
    for (i,p,f,ln,bs) in recs:
        parts=[];cur=[]
        for b in bs:
            if b==0xFF: parts.append(cur); cur=[]
            else: cur.append(b)
        if cur: parts.append(cur)
        A=parts[0] if parts else []
        C=parts[1] if len(parts)>1 else []
        T=parts[2] if len(parts)>2 else []
        ctl=('%02X'%C[0]) if C and C[0] in CTRL else ''
        w.writerow([i,'UNRESOLVED','UNRESOLVED','UNRESOLVED',str(off2idx.get('0x%06X'%f,'')),
            dec(A)+((' + 控制码%s: '%ctl)+dec(C[1:]) if C else ''),27,'0x%06X'%f,
            'page36/37 record(字形串A + 控制码段 + 参数/尾串)',dec(A),dec(C),dec(T),ctl,
            '页36 $9E00/$9F00 指针项 %d = $%04X(f 0x%06X)，页37 %dB 记录'%(i,p,f,ln)])
print('story-segments.csv 256 rows')
