# -*- coding: utf-8 -*-
# 递归反汇编 RAM 驻留解释器: 源 = page64 $8000-$83FF (f0x80010-0x8040F), 运行地址 = $5100-$54FF
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
SRC=0x80010
BASE_SRC=0x8000; BASE_RAM=0x5100
OFF=BASE_RAM-BASE_SRC   # 0x100 ... 正确: RAM = src + (0x5100-0x8000) mod 0x10000
OFF=(BASE_RAM-BASE_SRC)&0xFFFF   # = 0x7100? 0x5100-0x8000 = -0x2F00 => 0xD100
def s2r(cpu): return (cpu+0x2F00)&0xFFFF   # src 0x834F -> 0xB24F? no
# 实测: 源 $834F -> RAM $544F  => RAM = src - 0x2F00
def src2ram(cpu): return (cpu-0x2F00)&0xFFFF
def ram2src(ram): return (ram+0x2F00)&0xFFFF
def foff(ram): return SRC+(ram-BASE_RAM)

# 递归遍历: 种子 = 已知入口(被 ROM JMP/JSR 的 RAM 地址) + 源码顺序入口
seeds=set()
ROMJMP={0x541C:'$C030',0x5462:'$C720',0x5422:'$D499',0x5434:'$D52C',0x544F:'$D5AD',
        0x5100:'$EF63',0x545C:'$F4CC',0x5337:'$F84D',0x5458:'page64$8355(JMP $5236)'}
seeds.update(ROMJMP.keys())
seeds.add(0x5100); seeds.add(0x5236)
ins={}
work=list(seeds)
while work:
    ram=work.pop()
    if ram in ins or not (0x5100<=ram<0x5500): continue
    d=R.decode(raw,foff(ram),ram)
    if d is None: continue
    ins[ram]=d
    m=d['mnemonic']
    if m not in ('RTS','RTI','JMP'):
        work.append(ram+d['length'])
    t=d.get('target')
    if t is not None and 0x5100<=t<0x5500:
        work.append(t)
print('=== RAM 驻留解释器 递归反汇编 (%d 条) 源=page64 $8000-$83FF ==='%len(ins))
print('ROM 固定bank 入口: '+'  '.join('$%04X(%s)'%(k,v) for k,v in sorted(ROMJMP.items())))
print()
order=sorted(ins)
for ram in order:
    d=ins[ram]
    src=ram2src(ram)
    fm=R.fmt_insn(d)
    print('RAM $%04X (=src $%04X)  %-14s %s'%(ram,src,' '.join('%02X'%x for x in d['bytes']),fm))
gap=[r for r in range(0x5100,0x5500) if r not in ins]
print()
print('未覆盖(数据/状态)字节数:',len(gap))
if gap:
    runs=[];s=gap[0];p=gap[0]
    for x in gap[1:]:
        if x!=p+1: runs.append((s,p)); s=x
        p=x
    runs.append((s,p))
    print('空洞区间:',' '.join('$%04X-$%04X'%(a,b) for a,b in runs))