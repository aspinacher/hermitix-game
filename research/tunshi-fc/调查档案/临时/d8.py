# -*- coding: utf-8 -*-
# 反汇编指定 cpu 窗口(固定 bank 或指定 bank/page), 并对 $C000 调用者窗口做上下文核对
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()

def foff_fix(cpu): return 0x9C010+(cpu-0xC000)
def foff_bank(bank,cpu):
    # 可变 bank 常规映射: $8000-$9FFF=page 2b, $A000-$BFFF=page 2b+1
    if cpu>=0xA000: return 0x10+bank*0x4000+0x2000+(cpu-0xA000)
    return 0x10+bank*0x4000+(cpu-0x8000)

def show(bank,cpu0,cpu1,label=''):
    print('===== %s  bank=%d  $%04X-$%04X ====='%(label,bank,cpu0,cpu1))
    f = foff_fix if bank==39 else (lambda c: foff_bank(bank,c))
    c=cpu0
    while c<cpu1:
        d=R.decode(raw,f(c),c)
        if d is None:
            print('  %04X  ???'%c); c+=1; continue
        print('  %04X  f=%06X  %-14s %s'%(c,f(c),' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
        c+=d['length']
    print()

show(39,0xD500,0xD600,'固定bank派发表区')
show(39,0xC100,0xC200,'固定bank文本渲染器续')

# $C000 的两个真实调用者上下文
show(0,0xB9A0,0xBA00,'bank0/page1 caller of $C000')
show(5,0x9400,0x9480,'bank5/page10 caller of $C000')