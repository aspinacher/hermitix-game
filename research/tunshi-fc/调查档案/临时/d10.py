# -*- coding: utf-8 -*-
# 1) 核对 $C000 的两个 bank 调用者 2) 全 PRG 搜 STA $51/$52/$53 脚本流设置点
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
def foff_bank(bank,cpu):
    if cpu>=0xA000: return 0x10+bank*0x4000+0x2000+(cpu-0xA000)
    return 0x10+bank*0x4000+(cpu-0x8000)
def show(bank,cpu0,cpu1,label=''):
    print('===== %s bank=%d $%04X-$%04X ====='%(label,bank,cpu0,cpu1))
    c=cpu0
    while c<cpu1:
        d=R.decode(raw,foff_bank(bank,c),c)
        if d is None: print('  %04X ???'%c); c+=1; continue
        print('  %04X f=%06X %-14s %s'%(c,foff_bank(bank,c),' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
        c+=d['length']
    print()
show(0,0xB9A0,0xBA10,'bank0/page1 -> JSR $C000')
show(5,0x93E0,0x9490,'bank5/page10 -> JSR $C000')

print('===== 全 PRG 扫: STA/STY/STX $51/$52/$53 (脚本流指针/PC 设置) =====')
pat={0x51:'$51',0x52:'$52',0x53:'$53'}
i=0x10; res=[]
while i<len(raw)-2:
    op=raw[i]; zp=raw[i+1]
    if op in (0x85,0x86,0x95) and zp in pat:      # STA zp / STX zp / STA zp,X? 0x95 = STA zp,X
        f=i; bank=(f-0x10)//0x4000
        if op==0x95:
            cpu=0x8000+((f-0x10)%0x2000); pg=bank*2
        else:
            cpu=0x8000 if 0 else 0; pg=None
            if bank==39: cpu=0xC000+((f-0x10)-39*0x4000)
            else:
                pg=bank*2 if ((f-0x10)%0x4000)<0x2000 else bank*2+1
                base=0x8000 if pg%2==0 else 0xA000
                cpu=base+((f-0x10)%0x2000)
        res.append((f,op,zp,bank,cpu,pg))
    i+=1
print('hits',len(res))
for f,op,zp,bank,cpu,pg in res:
    print('  f=%06X %s b%s cpu=$%04X%s'%(f,{0x85:'STA',0x86:'STX',0x95:'STA,X'}[op],bank,cpu,' pg%s'%pg if pg else ''))