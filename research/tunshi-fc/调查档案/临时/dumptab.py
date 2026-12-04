#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读：对候选数据表地址做 dump + 定长记录（stride 4/6/8/10/12/16）解译。"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg


ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]

def dump(file_off, n=256, width=16):
    bs = raw[file_off:file_off+n]
    for i in range(0, len(bs), width):
        print(' %05X  %s' % (file_off+i, ' '.join('%02X' % x for x in bs[i:i+width])))

def show_u16(file_off, n, stride):
    """以 stride 切记录，每记录打印 u16 字段"""
    bs = raw[file_off:file_off+n]
    m = len(bs)//stride
    print('  -- stride=%d, %d records, u16 LE fields --' % (stride, m))
    for r in range(m):
        rec = bs[r*stride:(r+1)*stride]
        f = []
        for k in range(0, stride-1, 2):
            v = rec[k] | (rec[k+1] << 8)
            f.append('%d' % v)
        # 附 BCD 判读
        fb = []
        for k in range(0, stride-1, 2):
            hi = rec[k] >> 4; lo = rec[k] & 15
            if hi <= 9 and lo <= 9:
                fb.append('%d' % (hi*10+lo))
            else:
                fb.append('-')
        print('   r%-3d %s   BCD:%s' % (r, ' '.join('%5d' % int(x) for x in f), ' '.join('%3s' % x for x in fb)))

def show_u8(file_off, n, stride):
    bs = raw[file_off:file_off+n]
    m = len(bs)//stride
    print('  -- stride=%d, %d records, u8 fields --' % (stride, m))
    for r in range(min(m, 40)):
        rec = bs[r*stride:(r+1)*stride]
        print('   r%-3d %s' % (r, ' '.join('%3d' % x for x in rec)))

CANDS = eval(sys.argv[1]) if len(sys.argv) > 1 else []
for (name, off, n) in CANDS:
    print('=' * 78)
    print('%s  file 0x%05X' % (name, off))
    print('=' * 78)
    dump(off, min(n, 256))
    for st in (4, 6, 8, 10, 12, 16):
        if st <= n:
            show_u16(off, n, st)
            print()