#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描：全 ROM 256B 块画像。
每块输出：小值(<0x80)占比、唯一值数、最长同值游程、疑似代码字节占比、
         >=0x80 且 !=FF 的占比(文本特征)、块内熵近似。
用单字符码打印，便于目视扫表。"""
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
BLK = 256
CODEOPS = set([0x20,0x60,0x4C,0x40,0xA9,0x8D,0x85,0xAD,0xD0,0xF0,0xBD,0xB1,0xA2,
               0xE8,0xC8,0xCA,0x88,0x10,0x90,0xC9,0xA5,0x86,0x84,0xA0,0x48,0x68,0x08,0x28,0x18,0x38,0x78,0xB8,0x58,0xD8,0xF8,0xE9,0x0A,0x4A,0x2A,0x6A,0x24,0x2C,0xC6,0xE6,0xEE,0xCE,0xA1,0xB9,0x99,0x9D,0x91,0x81,0xE0,0xC0,0xE4,0xC4,0x8A,0xAA,0x98,0xB4,0xB5,0x94,0x95])
rows=[]
for o in range(0, N, BLK):
    s = prg[o:o+BLK]
    small = sum(1 for x in s if x < 0x80)
    txt = sum(1 for x in s if x >= 0x80 and x != 0xFF)
    uniq = len(set(s))
    # longest run
    mx=1; c=1
    for i in range(1,len(s)):
        if s[i]==s[i-1]: c+=1; mx=max(mx,c)
        else: c=1
    code = sum(1 for x in s if x in CODEOPS)
    rows.append((o, small/len(s), uniq, mx, code/len(s), txt/len(s)))

# classification per block
def cls(r):
    o, sm, uq, mx, code, txt = r
    tag=[]
    if mx >= 40: tag.append('RUN')       # 长同值游程 → 地图/填充
    if txt >= 0.35: tag.append('TXT')    # 文本
    if code >= 0.28: tag.append('CODE')
    if sm >= 0.90 and uq <= 60 and mx <= 20: tag.append('TAB?')  # 小值+低card+无长run → 数值表候选
    return '/'.join(tag) if tag else '.'

print('块画像（256B/块）。列: 文件偏移 TAB? small uniq maxrun code txt')
cur=None
for i,r in enumerate(rows):
    o,sm,uq,mx,code,txt = r
    c = cls(r)
    if 'TAB?' in c:
        print(' %05X bank%02d boff=%04x small=%.2f uniq=%d maxrun=%d code=%.2f txt=%.2f  %s' % (
            0x10+o, o//0x4000, o%0x4000, sm, uq, mx, code, txt, c))