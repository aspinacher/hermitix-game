# -*- coding: utf-8 -*-
# 1) page64 源 -> RAM $5100-$54FF 影子拷贝; 反汇编 0x8035F (= RAM $544F)
# 2) 页29( $A000-$BFFF ) $A400/$A600/$A800/$AA00 指针表
# 3) 固定bank $D5AD JMP $544F 校验
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
def foff_page(p,cpu): return 0x10+p*0x2000+(cpu-0xA000 if cpu>=0xA000 else cpu-0x8000)
def show_page(p,cpu0,cpu1,label=''):
    print('===== %s page=%d $%04X-$%04X ====='%(label,p,cpu0,cpu1))
    c=cpu0
    while c<cpu1:
        d=R.decode(raw,foff_page(p,c),c)
        if d is None: print('  %04X ???'%c); c+=1; continue
        print('  %04X f=%06X %-14s %s'%(c,foff_page(p,c),' '.join('%02X'%x for x in d['bytes']),R.fmt_insn(d)))
        c+=d['length']
    print()
print('===== 校验 固定bank $D5AD =====')
f=0x9C010+(0xD5AD-0xC000)
print('  f=%06X bytes=%s'%(f,' '.join('%02X'%x for x in raw[f:f+3])))
print()
# RESET: reg6<-0x40 => page 64 at $8000-$9FFF ; 1KB 拷贝 $8000 -> $5100
# => RAM $544F <== page64 $834F
show_page(64,0x8340,0x8440,'page64 source of RAM $5340-$5440')
print('===== 页29 $A400/$A600/$A800/$AA00 指针表区 raw =====')
for base in (0xA400,0xA600,0xA800,0xAA00):
    fo=foff_page(29,base)
    print('--- page29 cpu $%04X (f=%06X) 前 64B ---'%(base,fo))
    for i in range(0,64,16):
        print('   %04X  %s'%(base+i,' '.join('%02X'%x for x in raw[fo+i:fo+i+16])))
    # 试解释为 u16 LE
    vals=[raw[fo+i]|(raw[fo+i+1]<<8) for i in range(0,64,2)]
    print('   u16LE:', ' '.join('%04X'%v for v in vals))
    print()