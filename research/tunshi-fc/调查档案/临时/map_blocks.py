#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_blocks.py — 解析 8KB page 0x32 (file 0x64010-) 的 per-cell 表与 tile-block 表（只读）。

per-cell 表: CPU $9000 + (row*32 + col)*2, 每 cell 2 字节 (b0=block index, b1=8KB bank)
tile-block : 8KB page b1 内 CPU $8000 + b0*72, 72 字节/块
"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

RAW = romcfg.resolve_rom('original')
raw = open(RAW, 'rb').read()
prg = raw[0x10:]

P32 = 0x32 * 0x2000            # PRG offset of 8KB page 0x32
TAB = P32 + 0x1000             # CPU $9000


def scan_table(nrows=16, ncols=32):
    cells = []
    for r in range(nrows):
        row = []
        for c in range(ncols):
            o = TAB + (r * 32 + c) * 2
            row.append((prg[o], prg[o + 1]))
        cells.append(row)
    return cells


def block_bytes(b1, b0):
    """8KB page b1 at CPU $8000 + b0*72, 72 字节"""
    o = b1 * 0x2000 + b0 * 72
    return prg[o:o + 72]


if __name__ == '__main__':
    nrows = int(sys.argv[1]) if len(sys.argv) > 1 else 16
    cells = scan_table(nrows, 32)
    banks = collections.Counter()
    idxs = collections.Counter()
    for row in cells:
        for b0, b1 in row:
            banks[b1] += 1
            idxs[b0] += 1
    print('=== per-cell 表 $9000 (file 0x%05X) %d 行 × 32 列 ===' % (TAB + 0x10, nrows))
    print('b1(bank) 分布:', dict(sorted(banks.items())))
    print('b0(block) 取值数:', len(idxs), ' 范围: min=%d max=%d' % (min(idxs), max(idxs)))
    for r, row in enumerate(cells):
        print('row%2d: ' % r + ' '.join('%02X%02X' % (b0, b1) for b0, b1 in row))
    print()
    print('=== tile-block 抽样 (b0, b1) -> 72 字节 ===')
    seen = set()
    for r, row in enumerate(cells):
        for c, (b0, b1) in enumerate(row):
            if (b0, b1) in seen:
                continue
            seen.add((b0, b1))
            blk = block_bytes(b1, b0)
            fo = 0x10 + b1 * 0x2000 + b0 * 72
            print('cell(%d,%d) b0=%02X b1=%02X file 0x%05X' % (r, c, b0, b1, fo))
            for rr in range(0, 72, 8):
                print('    ', ' '.join('%02X' % x for x in blk[rr:rr + 8]))
            if len(seen) >= 6:
                break
        if len(seen) >= 6:
            break