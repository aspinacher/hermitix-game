#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读辅助：固定 bank 操作数普查 + 数据表候选扫描。不修改任何档案。"""
import sys, collections, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
FIX = len(prg) - 0x4000          # 0x9C000 in prg coords -> file 0x9C010

def cpu2file(cpu):
    return 0x10 + FIX + (cpu - 0xC000)

def b2file(b, off):
    return 0x10 + b*0x4000 + off

def hexdump(base, bs, width=16):
    out = []
    for i in range(0, len(bs), width):
        out.append('%05X  %s' % (base+i, ' '.join('%02X' % x for x in bs[i:i+width])))
    return '\n'.join(out)

if __name__ == '__main__':
    pass