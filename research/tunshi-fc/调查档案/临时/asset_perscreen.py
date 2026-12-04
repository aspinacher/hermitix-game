#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_perscreen.py — 定位按屏切页上传入口 $C5BB(带MMC3切页 $C4DB)的调用者,刻画其他画面CHR源。"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM,'rb').read(); prg = raw[0x10:]
FB = len(prg) - 0x4000
# 搜索 JSR $C5BB / JSR $C4DB / JMP $C5BB 全 PRG
for target, nm in [(0xC5BB,'C5BB'),(0xC4DB,'C4DB'),(0xC6E5,'C6E5-mmc3cfg')]:
    hits = []
    for off in range(len(prg)-2):
        if prg[off] in (0x20,0x4C):
            t = (prg[off+2]<<8)|prg[off+1]
            if t == target:
                m = 'JSR' if prg[off]==0x20 else 'JMP'
                loc = 'C:%04X'%(0xC000+(off-FB)) if FB<=off<FB+0x4000 else 'bank%d f0x%05X'%(off//0x4000, off+0x10)
                hits.append((off+0x10, m, loc))
    print('%s: %d refs -> %s' % (nm, len(hits), hits if len(hits)<=20 else hits[:20]))

# 反汇编固定 bank 里一个 $C5BB 调用点上下文($C52C JSR $C5B2 已被19/20 bank 调)
def d(cpu, n):
    off=FB+(cpu-0xC000); cur=cpu; out=[]
    for _ in range(n):
        dd=R.decode(prg,off,cur)
        if dd is None: out.append((cur,'.byte $%02X'%prg[off])); off+=1;cur+=1;continue
        out.append((cur,'%-9s %s'%(' '.join('%02X'%x for x in dd['bytes']),R.fmt_insn(dd)))); off+=dd['length'];cur+=dd['length']
    return out
print('\n=== $C52C 起 30 条(JSR 分派上传器, bank19/20调用) ===')
for cpu,txt in d(0xC52C,30): print(' C:%04X  %s'%(cpu,txt))
print('\n=== 切页上传 $C5B8->$C5BB->$C4DB 上下文 ===')
for cpu,txt in d(0xC5B8,10): print(' C:%04X  %s'%(cpu,txt))