# -*- coding: utf-8 -*-
import csv, io, collections, sys
sys.path.insert(0,'工具链')
import romtool as R
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read()
B17=0x10+17*0x4000; B14=0x10+14*0x4000
# 1) 页36/37 记录里的控制码统计
PTR_LO=0x6DE10; PTR_HI=0x6DF10
ptrs=[(raw[PTR_HI+i]<<8)|raw[PTR_LO+i] for i in range(256)]
prg=raw[0x10:]
def f_of(p): return 0x6E010+(p-0xA000)
cc=collections.Counter(); cclen=collections.Counter()
for i,p in enumerate(ptrs):
    q=ptrs[i+1] if i+1<256 else p
    ln=q-p if 0<q-p<=40 else 30
    bs=prg[f_of(p):f_of(p)+ln]
    parts=[];cur=[]
    for b in bs:
        if b==0xFF: parts.append(cur);cur=[]
        else: cur.append(b)
    if cur: parts.append(cur)
    if len(parts)>1 and parts[1] and 0xB0<=parts[1][0]<=0xBA:
        cc['%02X'%parts[1][0]]+=1; cclen[(('%02X'%parts[1][0]),len(parts[1]))]+=1
print('=== 页36/37 记录 控制码统计 ===')
for k,v in sorted(cc.items()): print('  $%s : %d 次 ; 段长分布 %s'%(k,v,sorted(collections.Counter(l for (c,l),n in cclen.items() if c==k).items())))
# 2) bank17 WRAM 写点
w=collections.Counter()
c=0x8000
while c<0xC000:
    f=B17+(c-0x8000)
    d=R.decode(raw,f,c)
    if d is None: c+=1; continue
    m=d['mnemonic']
    op=d['operand']
    t=d.get('target')
    if isinstance(t,int) and 0x6000<=t<0x7000:
        w['%s %s'%(m,d['operand'])]+=1
    c+=d['length']
print('=== bank17 涉及 WRAM $6000-$6FFF 的指令 top40 ===')
for k,v in w.most_common(40): print('  %-14s %d'%(k,v))
