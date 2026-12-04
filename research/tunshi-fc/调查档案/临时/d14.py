# -*- coding: utf-8 -*-
# 跑测: 配对捕获 拷贝循环 的 源地址($8000-$9FFF 读) 与 目的地址($5100-$54FF 写)
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import nesemu
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=io.open(ROM,'rb').read()
nes=nesemu.NES(bytearray(raw),fixed_mode='A',trace=False)
nes.reset()

log=[]   # ('W',addr,val) ('R',addr,val)
ow=nes.write; ordr=nes.read
def hw(addr,val):
    if 0x5100<=addr<0x5500: log.append(('W',addr,val&0xFF))
    return ow(addr,val)
def hr(addr):
    v=ordr(addr)
    if 0x8000<=addr<0xA000 and nes.pc==0xEEF1: log.append(('R',addr,v))
    return v
nes.write=hw; nes.read=hr
nes.run_frames(60)

ws=[l for l in log if l[0]=='W']
rs=[l for l in log if l[0]=='R']
print('写 $5100-$54FF: %d 条 ; 读 $8000-$9FFF @pc=$EEF1: %d 条'%(len(ws),len(rs)))
print('写 span: $%04X..$%04X'%(ws[0][1],ws[-1][1]))
print('读 span: $%04X..$%04X'%(rs[0][1],rs[-1][1]))
print('前24条配对:')
for i in range(min(24,len(ws))):
    print('   src=$%04X -> dst=$%04X val=$%02X'%(rs[i][1] if i<len(rs) else 0, ws[i][1], ws[i][2]))
# 源 CPU 地址 -> 文件偏移(用 nes.prg_off)
print()
print('拷贝源文件偏移 f0 =', hex(nes.prg_off(rs[0][1])) if rs else '?')
srcpage=nes.prg_off(rs[0][1])
sram=bytes(nes.sram5)
io.open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/sram5.bin','wb').write(sram)
romsrc=raw[srcpage:srcpage+0x400]
m=sum(1 for i in range(0x400) if romsrc[i]==sram[i])
print('ROM f0x%06X 起 1KB 与 RAM $5100-$54FF 相同字节: %d/1024'%(srcpage,m))

print()
print('=== 反汇编 RAM 驻留代码 $5100-$54FF (源 ROM f0x%06X) ==='%srcpage)
def ro(src): 
    def g(cpu): return src+(cpu-0x5100)
    return g
f=ro(srcpage)
c=0x5100
while c<0x5500:
    d=R.decode(raw,f(c),c)
    if d is None: print('  %04X ???'%c); c+=1; continue
    print('  $%04X f=%06X %-14s %s'%(c,f(c),' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
    c+=d['length']