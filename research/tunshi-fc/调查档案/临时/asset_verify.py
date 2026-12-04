#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_verify.py — 验证标题 CHR-RAM 与 boot 源一致(差异=标题专用); 反汇编调色板上传例程找其数据源。"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read(); prg = raw[0x10:]
FIXED_BASE = len(prg) - 0x4000

# ---- 标题 CHR-RAM vs boot 源 ----
BOOT_OFF, BOOT_LEN = 0x37210, 0xE00
boot = raw[BOOT_OFF:BOOT_OFF+BOOT_LEN]
chrram = open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/dmp_title/chrram.bin','rb').read()
mism = []
def cmp(seg_name, chr_range, src_start):
    ci = chrram[chr_range[0]:chr_range[1]+1]
    si = boot[src_start:src_start+(chr_range[1]-chr_range[0]+1)]
    d = sum(1 for a,b in zip(ci,si) if a!=b)
    print('%s: CHR $%04X-$%04X vs boot[0x%05X..]  mismatched_bytes=%d / %d' % (
        seg_name, chr_range[0], chr_range[1], BOOT_OFF+src_start, d, len(ci)))
    return d
print('=== 标题 CHR-RAM vs boot(0x37210) ===')
d_pt0 = cmp('PT0-a', (0x0000,0x0DFF), 0x0000)     # 标题 $0000-$0DFF 应= boot 前3584
d_pt1 = cmp('PT1-a', (0x1000,0x1DFF), 0x0000)     # 标题 $1000-$1DFF 应= boot 前3584
print('PT0 tail $0E00-$0FFF nonzero bytes = %d (boot 未覆盖区)' % sum(1 for x in chrram[0x0E00:0x1000] if x))
print('PT1 tail $1E00-$1FFF nonzero bytes = %d (boot 未覆盖区)' % sum(1 for x in chrram[0x1E00:0x2000] if x))
print('title-only diff (PT0a+PT1a) = %d  => 标题 CHR-RAM %s boot(镜像两份)' % (d_pt0+d_pt1, '≡' if (d_pt0+d_pt1)==0 else '≠'))

# ---- 反汇编调色板上传例程(写 pc=EFC7 附近) ----
def disasm(cpu, n):
    off = FIXED_BASE+(cpu-0xC000); cur=cpu; out=[]
    for _ in range(n):
        dd=R.decode(prg,off,cur)
        if dd is None: out.append((cur,'.byte $%02X'%prg[off])); off+=1;cur+=1;continue
        out.append((cur,'%-9s %s'%(' '.join('%02X'%x for x in dd['bytes']),R.fmt_insn(dd)))); off+=dd['length'];cur+=dd['length']
    return out
print('\n=== 调色板上传例程 $EFB0 起 40 条 (找源 $03E0/$03F0 / $03xx) ===')
for cpu,txt in disasm(0xEFB0,40): print(' C:%04X  %s'%(cpu,txt))