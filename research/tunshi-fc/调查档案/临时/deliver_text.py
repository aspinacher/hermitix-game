# -*- coding: utf-8 -*-
"""文本域交付物生成器（stats-analyst 复跑脚本）
输入：ROM + 数据表/数值/font-map.csv + 数据表/text-runs.csv
输出：数据表/文本/text-records.csv / story-segments.csv / scenario-runs.csv
"""
import csv, io, os
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):(r['推测汉字'],r['汉字证据']) for r in fm}
CTRL=set(range(0xB0,0xBB))

def dec(bs):
    out=[]
    for b in bs:
        if b==0xFF: out.append('⏐')       # FF = 记录终止
        elif b in CTRL: out.append('<%02X>'%b)
        else: out.append(HZ.get(b,('□','U'))[0])
    return ''.join(out)

# ---------- 1. 页36/37 已定位记录 ----------
PTR_LO=0x6DE10; PTR_HI=0x6DF10     # 页36 $9E00 / $9F00
BODY_LO=0x6E0F0; BODY_HI=0x6FD25   # 页37 记录体
lo=[prg[PTR_LO+i] for i in range(256)]
hi=[prg[PTR_HI+i] for i in range(256)]
ptrs=[(hi[i]<<8)|lo[i] for i in range(256)]
body=prg[BODY_LO:BODY_HI+1]
# FF 切分
recs=[]; start=0
for i,b in enumerate(body):
    if b==0xFF:
        recs.append((BODY_LO+start, body[start:i+1], i-start+1))
        start=i+1
recs = [(f,bs,l) for (f,bs,l) in recs if l>1]   # 丢掉裸 FF
starts={f for (f,bs,l) in recs}
ptr_hit={}
for i,p in enumerate(ptrs):
    fp = 0x6E010 + (p-0xA000)    # 页37 基址 f0x6E010, CPU $A000
    if fp in starts: ptr_hit.setdefault(fp,[]).append(i)

# ---------- 2. PRG 高字节游程（与 数据表/text-runs.csv 同一定义）----------
runs=[]; i=0; n=len(prg)
while i<n:
    if prg[i]>=0x80 and prg[i]!=0xFF:
        j=i
        while j+1<n and prg[j]>=0x80 and prg[j]!=0xFF and prg[j+1]>=0x80 and prg[j+1]!=0xFF:
            j+=1
        # romtool 语义: 成对高字节；这里取原始 >=0x80 且 !=FF 的极大游程
        k=i
        while k<n and prg[k]>=0x80 and prg[k]!=0xFF: k+=1
        if k-i>=8: runs.append((i, prg[i:k], k-i))
        i=k
    else: i+=1

# 参考字符集（页36/37 已定位记录的字形号频率）
from collections import Counter
cnt=Counter()
for f,bs,l in recs:
    for b in bs[1:]:
        if b not in CTRL and b!=0xFF: cnt[b]+=1
ref=set([b for b,c in cnt.most_common(96)])

rows=[]
# A: 已定位记录
for f,bs,l in recs:
    cpu=0xA000+(f-BODY_LO)
    bank=f//0x4000; boff=f%0x4000
    is_short = (bs[0] in CTRL)
    rtype='SHORT(control)' if is_short else 'LONG(word)'
    if is_short:
        note='FF-terminated; 控制码 $%02X + %d 参数 + FF'%(bs[0],l-2)
        txt=dec(bs)
    else:
        glyphs=[b for b in bs[0x0E:0x14] if b not in CTRL]
        tail=[b for b in bs[0x14:0x18] if b not in CTRL and b!=0xFF]
        note='FF-terminated; 14B 头 + 6 字形号(+$0E..+$13) + 4B 尾(+$14..+$17, +$15=字体标志) + FF'
        txt=dec(bs[0x0E:])
    hits=ptr_hit.get(f,[])
    if hits: note+='; 页36 $9E00/$9F00 指针项 %s'%(','.join(str(x) for x in sorted(hits)[:6]))
    rows.append(dict(bank=bank, prg_offset=f, seg_ptr_cpu='%04X'%cpu,
        raw_hex=' '.join('%02X'%b for b in bs[:16]), decoded=txt, note=note,
        source='PAGE36_37_RECORD', length=l, rtype=rtype, plaus='HANZI(located)'))
# B: PRG 高字节游程
for f,bs,l in runs:
    bank=f//0x4000; boff=f%0x4000
    cpu=0x8000+boff
    use=[b for b in bs if b not in CTRL]
    ratio=(sum(1 for b in use if b in ref)/len(use)) if use else 0
    nctrl=sum(1 for b in bs if b in CTRL)
    plaus='HANZI-LIKELY' if (ratio>=0.85 and nctrl==0 and l>=12) else ('MIXED' if ratio>=0.5 else 'CODE-FALSE-POSITIVE?')
    nxt = prg[f+l] if f+l<len(prg) else 0
    note='PRG 高字节游程(≥0x80,≠0xFF) len=%d; 下一字节=%02X%s; 参考字符集命中率 %.0f%%; 控制码 %d'%(
        l,nxt,'(FF)' if nxt==0xFF else '', ratio*100, nctrl)
    rows.append(dict(bank=bank, prg_offset=f, seg_ptr_cpu='%04X'%cpu,
        raw_hex=' '.join('%02X'%b for b in bs[:16]), decoded=dec(bs), note=note,
        source='PRG_HIGHBYTE_RUN', length=l, rtype='RUN', plaus=plaus))
rows.sort(key=lambda r:(r['prg_offset'], r['source']))
with io.open(ROOT+'数据表/文本/text-records.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['text_idx','bank','prg_offset','seg_ptr_cpu','raw_hex','decoded_hanzi_text','encoding_note',
                'source','length','rtype','plausibility'])
    for i,r in enumerate(rows):
        w.writerow([i,r['bank'],'0x%06X'%r['prg_offset'],'$'+r['seg_ptr_cpu'],r['raw_hex'],r['decoded'],r['note'],
                    r['source'],r['length'],r['rtype'],r['plaus']])
print('text-records.csv rows=%d (located=%d, runs=%d)'%(len(rows),len(recs),len(runs)))
