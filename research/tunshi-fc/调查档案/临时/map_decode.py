#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_decode.py — 把已实证的地图数据结构解码成 CSV（只读，不写 ROM）。

产物（写入 数据表/maps/）：
  map-grid.csv          160 列 x 32 行 的 cell 网格（每 cell = block_index + tile_bank）
  map-blocks.csv        每个 (block_index, tile_bank) 的 72 字节块（64 tile 码 + 8 尾部字节）
  tile-code-map.csv     tile 码 -> 8KB bank 0x1E/0x20/0x22/0x24 的 4 字节记录索引
  event-ptr-tables.csv  8KB bank 0x34 的 $6500 / $8800 / $8840 三张 256 项指针表
  map-bank-zones.csv    网格列的 tile_bank 分区
用法: python map_decode.py
"""
import os, csv, collections

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps'
raw = open(ROM, 'rb').read()
prg = raw[0x10:]

TAB_PRG = 0x32 * 0x2000 + 0x1000          # CPU $9000, 8KB page 0x32
NCOL, NROW = 160, 32                       # X-major: index = col*64 + row*2

os.makedirs(OUT, exist_ok=True)

# ---------- 1. map-grid.csv ----------
grid = []
for c in range(NCOL):
    row = []
    for r in range(NROW):
        o = TAB_PRG + c * 64 + r * 2
        row.append((prg[o], prg[o + 1]))
    grid.append(row)

with open(os.path.join(OUT, 'map-grid.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow(['col', 'row', 'block_index', 'tile_bank_8kb',
                'grid_file_offset', 'block_file_offset', 'evidence'])
    for c in range(NCOL):
        for r in range(NROW):
            b0, b1 = grid[c][r]
            go = 0x10 + TAB_PRG + c * 64 + r * 2
            bo = 0x10 + b1 * 0x2000 + b0 * 72
            w.writerow([c, r, '0x%02X' % b0, '0x%02X' % b1,
                        '0x%05X' % go, '0x%05X' % bo,
                        'D92B index=col*64+row*2; D96D LDA($00),Y; D97E JSR C6E5'])

# ---------- 2. map-blocks.csv ----------
seen = {}
for c in range(NCOL):
    for r in range(NROW):
        seen[grid[c][r]] = (c, r)

with open(os.path.join(OUT, 'map-blocks.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow(['block_index', 'tile_bank_8kb', 'file_offset', 'used_by_cols',
                'used_by_rows', 'tile_codes_64', 'tail_8', 'evidence'])
    for (b0, b1), (c, r) in sorted(seen.items()):
        o = b1 * 0x2000 + b0 * 72
        blk = prg[o:o + 72]
        cols = sorted({cc for cc in range(NCOL) for rr in range(NROW)
                       if grid[cc][rr] == (b0, b1)})
        rows = sorted({rr for cc in range(NCOL) for rr in range(NROW)
                       if grid[cc][rr] == (b0, b1)})
        w.writerow([('0x%02X' % b0), ('0x%02X' % b1), ('0x%05X' % (0x10 + o)),
                    ','.join(map(str, cols)) if len(cols) <= 12 else '%d cols' % len(cols),
                    ','.join(map(str, rows)) if len(rows) <= 12 else '%d rows' % len(rows),
                    ' '.join('%02X' % x for x in blk[:64]),
                    ' '.join('%02X' % x for x in blk[64:]),
                    'ptr = 0x8000 + b0*72 (D981-D9A5); read LDA($04),Y at F9D5'])

# ---------- 3. tile-code-map.csv ----------
# tile 码 -> 4 字节记录: 8KB page $DA60[$1D], page ($DA50[$1D]+3), 4 字节/码
def rd_fixed(cpu, n):
    o = 0x9C000 + (cpu - 0xC000)
    return prg[o:o + n]

DA50 = rd_fixed(0xDA50, 16)
DA60 = rd_fixed(0xDA60, 16)
DA96 = rd_fixed(0xDA96, 16)
FAEE = rd_fixed(0xFAEE, 16)

with open(os.path.join(OUT, 'tile-code-map.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow(['group_1D', 'block_bank_8kb', 'tile_code_page', 'cell_ptr_page',
                'attr_page', 'tile_code_table_file_offset'])
    for g in range(16):
        bank = DA60[g]
        page = DA50[g] + 3
        w.writerow([g, '0x%02X' % bank, '0x%02X' % page,
                    '0x%02X' % FAEE[g], '0x%02X' % DA96[g],
                    '0x%05X' % (0x10 + bank * 0x2000 + (page - 0x80) * 0x100)])

with open(os.path.join(OUT, 'tile-code-map.csv'), 'a', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow([])
    w.writerow(['tile_code', 'quadrant_bytes', 'file_offset(group0=0x1E)'])
    for g in (0x1E, 0x20, 0x22, 0x24):
        base = g * 0x2000
        page = DA50[0 if g == 0x1E else {0x20: 1, 0x22: 2, 0x24: 3}[g]] + 3
        for tc in range(0xA6):
            o = base + (page - 0x80) * 0x100 + tc * 4
            pass
    # 只导出 group 0 (bank 0x1E, page DA50[0]+3)
    g0 = 0x1E
    for tc in range(0xA6):
        o = g0 * 0x2000 + (DA50[0] + 3 - 0x80) * 0x100 + tc * 4
        w.writerow(['0x%02X' % tc, ' '.join('%02X' % x for x in prg[o:o + 4]),
                    '0x%05X' % (0x10 + o)])

# ---------- 4. event-ptr-tables.csv ----------
B34 = 0x34 * 0x2000
with open(os.path.join(OUT, 'event-ptr-tables.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow(['table', 'index', 'lo_byte_file_offset', 'hi_byte_file_offset',
                'pointer_cpu', 'pointer_file_offset', 'evidence'])
    for name, pg in (('$6500(->page $26)', 0x6500), ('$8800(lo)', 0x8800), ('$8840(hi)', 0x8840)):
        for i in range(256):
            lo = prg[B34 + pg - 0x8000 + i]
            hi = prg[B34 + 0x8840 - 0x8000 + i] if pg == 0x8800 else (
                prg[B34 + 0x8840 - 0x8000 + i] if pg == 0x8840 else 0x26)
            cpu = (hi << 8) | lo
            fo = 0x10 + B34 + (cpu - 0x8000) if 0x8000 <= cpu else None
            w.writerow([name, i,
                        '0x%05X' % (0x10 + B34 + pg - 0x8000 + i),
                        '0x%05X' % (0x10 + B34 + 0x8840 - 0x8000 + i) if pg == 0x8800 else '',
                        '0x%04X' % cpu,
                        '0x%05X' % fo if fo else '',
                        'D9FF LDA #$34 JSR $C6E5; DA04 LDA $6500,Y / DA0B LDA $8800,Y / DA10 LDA $8840,Y'])

# ---------- 5. map-bank-zones.csv ----------
with open(os.path.join(OUT, 'map-bank-zones.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.writer(f)
    w.writerow(['col_range', 'tile_bank_8kb', 'cells', 'note'])
    zone = []
    for c in range(NCOL):
        bs = collections.Counter(grid[c][r][1] for r in range(NROW))
        zone.append(bs)
    cur = None
    start = 0
    for c in range(NCOL + 1):
        b = None if c == NCOL else zone[c].most_common(1)[0][0]
        if b != cur:
            if cur is not None:
                w.writerow(['%d..%d' % (start, c - 1), '0x%02X' % cur,
                            '%d' % ((c - start) * NROW),
                            'dominant tile_bank in columns %d..%d' % (start, c - 1)])
            if c < NCOL:
                cur = b
                start = c

print('written to', OUT)
for n in sorted(os.listdir(OUT)):
    print('  %-24s %8d bytes' % (n, os.path.getsize(os.path.join(OUT, n))))