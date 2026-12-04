# -*- coding: utf-8 -*-
# bank30 page60/61 事件脚本驱动区反汇编 + 固定 bank $D549-$D580/$544F 原文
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
def rawdump(cpu0,n,label=''):
    print('--- raw %s $%04X ---'%(label,cpu0))
    fx=0x9C010+(cpu0-0xC000)
    for i in range(0,n,16):
        print('  %04X  %s'%(cpu0+i,' '.join('%02X'%x for x in raw[fx+i:fx+i+16])))
    print()

show(30,0x8500,0x8600,'bank30/pg60 $C000相关调用密集区')
rawdump(0xD530,0x60,'固定bank D530')
show(39,0x5440,0x5470,'固定bank $544F')