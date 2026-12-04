#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""rd.py — 区域线性反汇编（只读）
用法: python rd.py <prg内偏移> <CPU基址> <条数> [prg内偏移2 CPU2 条数2 ...]
例: python rd.py 0x9F1DC F1CC 120
"""
import sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

raw = open(romcfg.resolve_rom('original'), 'rb').read()
prg = raw[0x10:]

i = 1
while i + 2 < len(sys.argv) + 1 and i + 2 <= len(sys.argv):
    off = int(sys.argv[i], 16)
    cpu = int(sys.argv[i + 1], 16)
    cnt = int(sys.argv[i + 2], 10)
    i += 3
    print('==== prg 0x%05X (file 0x%05X) CPU $%04X x%d ====' % (off, off + 0x10, cpu, cnt))
    p, c, n = off, cpu, 0
    while n < cnt and p < len(prg):
        d = R.decode(prg, p, c)
        if d is None:
            print('  %04X  %02X        .byte $%02X' % (c, prg[p], prg[p]))
            p += 1; c += 1; n += 1
            continue
        bs = ' '.join('%02X' % x for x in d['bytes'])
        print('  %04X  %-8s %s' % (c, bs, R.fmt_insn(d)))
        p += d['length']; c += d['length']; n += 1
    print()