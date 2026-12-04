# -*- coding: utf-8 -*-
# 固定 bank 顺序反汇编 + 全 PRG 引用扫描
# 目标: 1) 正确切开 $C000-$C0FF 文本渲染器例程边界  2) 找出所有 JSR/JMP $C0xx 的调用者
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=io.open(ROM,'rb').read()
FIX=0x9C010
def foff(cpu): return FIX+(cpu-0xC000)

def seq(cpu0,cpu1):
    out=[]; c=cpu0
    while c<cpu1:
        d=R.decode(raw,foff(c),c)
        if d is None:
            print('cpu=%04X f=%06X ???'%(c,foff(c))); c+=1; continue
        out.append((c,foff(c),d))
        c+=d['length']
    return out

print('===== A. $C000-$C0FF 顺序反汇编 (R.decode, 自 $C000 对齐) =====')
rows=seq(0xC000,0xC100)
for c,f,d in rows:
    print('C:%04X  f=%06X  %-14s %s'%(c,f,' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
print('total insns', len(rows))
print()

print('===== B. 全 PRG 扫描: JSR/JMP/JMP-ind 目标落在 $C000-$C1FF =====')
# 指令编码: JSR abs=20 lo hi ; JMP abs=4C lo hi ; JMP (ind)=6C lo hi
LO,HI=0x00,0x01   # 我们关心 $C000-$C1FF => hi 在 C0-C1
hits=[]
prg_start=0x10
prg_end=len(raw)
i=prg_start
while i<prg_end-2:
    op=raw[i]
    if op in (0x20,0x4C,0x6C):
        lo=raw[i+1]; hi=raw[i+2]
        tgt=(hi<<8)|lo
        if 0xC000<=tgt<=0xC1FF:
            # 判断 file offset 落在哪个 bank / cpu 窗口
            f=i
            bank=(f-0x10)//0x4000
            cpu=None; page=None
            if bank<40:
                if bank==39:
                    cpu=0xC000+((f-0x10)-39*0x4000)
                else:
                    # 可变 bank: 常规映射 $8000-$FFFF, 页 = bank*2 / bank*2+1
                    page=bank*2 if ((f-0x10)%0x4000)<0x2000 else bank*2+1
                    base=0x8000 if page%2==0 else 0xA000
                    cpu=base+((f-0x10)%0x2000)
            mnem={0x20:'JSR',0x4C:'JMP',0x6C:'JMP(ind)'}[op]
            hits.append((f,mnem,tgt,bank,cpu,page))
    i+=1
print('hits', len(hits))
agg={}
for f,m,tgt,bank,cpu,page in hits:
    agg.setdefault(tgt,[]).append((f,m,bank,cpu,page))
for tgt in sorted(agg):
    lst=agg[tgt]
    print('--- target $%04X : %d 处引用'%(tgt,len(lst)))
    for f,m,bank,cpu,page in lst:
        s='f=%06X %s b%s'%(f,m,bank)
        if cpu is not None: s+=' cpu=$%04X'%cpu
        if page is not None: s+=' page%s'%page
        print('    ',s)