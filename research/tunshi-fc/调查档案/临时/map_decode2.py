#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_decode2.py — 世界地图数据权威解码器（v2，全部实证自 ROM $D8F0-$DA20 / $DA50 / $DA60）

实证链路（固定 bank 反汇编 + 数据搜索双证据）:
  1) 网格页:   bank 0x32 → CPU $9000 (prg 0x65010)
               格指针 = $9000 + $0D*64 + $0F*2
               $0D ∈ [0,128) 列, $0F ∈ [0,32) 行  →  128×32 = 4096 格 = 8KB 整页
               每格 2 字节 = (block_index, tile_bank)
               [$D91B-$D93F: LDA $0F×2→$F3; LDA $0D ×6 ASL; ADC $F3; ADC #$90→高位]
  2) 块:       块基址 CPU = $8000 + block_index*64, bank = 格内 tile_bank
               块 = 128 字节 = 64 tile 索引(8×8) + 64 属性字节(8×8 位图)
               tile 索引偏移 = ($0C/2)*8 + ($0E/2)
               属性字节偏移 = $0C/2 + $40
               [$D96E-$D99B: TAX; LDA($00),Y; JSR $C6E5→切bank; ASL×6]
  3) tile 表:  表基 CPU = $8300 + tile_index*4 (group 0), bank = $DA60[$1D]
               $DA60 = 1E×4, 20×4, 22×4, 24×4     (block/tile bank by group)
               $DA50 = 80,8D,9A,A7 循环            (CPU 页偏移, 组内 0xD00 步长)
               组内 4 段: CPU $8300/$9000/$9D00/$AA00 (bank 0x1E 段)
               记录 4 字节 = (TL, BL, TR, BR) 象限 8×8 CHR 瓦片编号
               Y=($0C odd?2:0)+($0E odd?1:0) → 0=TL 1=BL 2=TR 3=BR [$D9DB-$D9EA]
               +$03 页修正: $D9C4 ADC #$03 ($8000→$8300 主路径; 属性位清 0 时用 $8000 备用表)
               [$D9A9-$D9EA + 数据搜索命中 prg 0x3C300 = "03 06 03 09 30 31 56 28"]
  4) attr 表:  CPU $8800 + tile_index*4 (group 0), 256 条 × 4 字节 (象限属性, 值域 0x80-0xFE)
  5) 事件表:   bank 0x34 → $6500/$8800/$8840 三张 256 项 × 2 字节指针 ($1F 索引)
               事件数据流 = ($0C,$0D,$0E,$action...) 坐标匹配 [$D9EF-$DA25]

输出: 数据表/maps/world-grid.csv, blocks-128B.csv, tile-table.csv,
      tile-table-alt.csv, attr-table.csv, event-ptr-tables.csv, map-format.md
"""
import csv, os, collections

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps'

raw = open(ROM, 'rb').read()
PRG = raw[0x10:]

NCOL, NROW = 128, 32
GRID_BASE = 0x32 * 0x2000 + 0x1000                  # 0x65000 (CPU $9000, file=+0x10)
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x1E, 0x1E, 0x1E, 0x20, 0x20, 0x20, 0x20,
        0x22, 0x22, 0x22, 0x22, 0x24, 0x24, 0x24, 0x24]

def tile_base(g):
    """tile 表 CPU 基址 (含 +3 页主路径) = CPU $8300 group段g%4"""
    return DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + 0x300

def tile_base_alt(g):
    return DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100)

def attr_base(g):
    return DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + 0x800

# ---------------- 1) 世界网格 ----------------
print('[1] 世界网格 128x32 ...')
grid = []
for D in range(NCOL):
    for F in range(NROW):
        off = GRID_BASE + D * 64 + F * 2
        b, tb = PRG[off], PRG[off + 1]
        grid.append((D, F, b, tb, off))

zones = collections.defaultdict(collections.Counter)
for D, F, b, tb, off in grid:
    zones[tb][D] += 1
zline = sorted(zones.items(), key=lambda kv: kv[0])

with open(os.path.join(OUT, 'world-grid.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['col_0D', 'row_0F', 'block_index', 'tile_bank_8kb',
                'grid_prg_offset', 'file_offset', 'evidence'])
    for D, F, b, tb, off in grid:
        w.writerow([D, F, b, tb, off, off + 0x10,
                    'idx=$0D*64+$0F*2 @$D91B-$D93F; page bank0x32 CPU$9000'])

with open(os.path.join(OUT, 'map-bank-zones.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['tile_bank_8kb', 'cells', 'col_range', 'note'])
    for tb, cnt in zline:
        cols = [D for D, F, b, t, o in grid if t == tb]
        w.writerow([tb, cnt, '%d..%d' % (min(cols), max(cols)),
                    'tile_bank zone (D-major)'])

# ---------------- 2) 块 (128 字节) ----------------
print('[2] 块 128B (64 tile 索引 + 64 属性字节) ...')
blocks = {}
for D, F, b, tb, off in grid:
    key = (tb, b)
    if key not in blocks:
        boff = tb * 0x2000 + b * 64
        blocks[key] = PRG[boff:boff + 128]
    blocks.setdefault('used', {}).setdefault(key, []).append((D, F))

with open(os.path.join(OUT, 'blocks-128B.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['tile_bank_8kb', 'block_index', 'block_prg_offset',
                'tile_idx_64_x8', 'attr_bytes_64_x8',
                'used_by_cols', 'used_by_rows', 'evidence'])
    for (tb, b) in sorted(k for k in blocks if k != 'used'):
        data = blocks[(tb, b)]
        idx = list(data[:64])
        attr = list(data[64:128])
        uses = blocks['used'][(tb, b)]
        w.writerow([tb, b, tb * 0x2000 + b * 64,
                    ' '.join('%02X' % x for x in idx),
                    ' '.join('%02X' % x for x in attr),
                    ','.join(str(c) for c, _ in uses) if len(uses) < 40 else '%d cols+rows' % len(uses),
                    ','.join(str(r) for _, r in uses) if len(uses) < 40 else '%d cells' % len(uses),
                    'block=$8000+idx*64 @D981-D99B; 64B idx + 64B attr @D9B3($40)'])

# ---------------- 3) tile 表 + attr 表 ----------------
print('[3] tile 表 / attr 表 (16 group) ...')
def dump_table(base, n=256, rec=4):
    rows = []
    for i in range(n):
        o = base + i * rec
        rows.append(list(PRG[o:o + rec]))
    return rows

with open(os.path.join(OUT, 'tile-table.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['group_1D', 'tile_index', 'quad_TL', 'quad_BL', 'quad_TR', 'quad_BR',
                'cpu_base', 'table_prg_offset', 'evidence'])
    for g in range(16):
        b = tile_base(g)
        cpu0 = 0x8000 + ((DA50[g % 4] - 0x80) * 0x100) + 0x300
        for i, rec in enumerate(dump_table(b)):
            w.writerow([g, i] + rec + [hex(cpu0 + i * 4),
                                       b + i * 4,
                                       '$8300+idx*4 (+$03页 @D9C4); bank $DA60[$1D]'])
        # alt 表每 group 也导出（走 tile-table-alt.csv）
    for g in range(16):
        b = tile_base_alt(g)
        pass

with open(os.path.join(OUT, 'tile-table-alt.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['group_1D', 'tile_index', 'quad_TL', 'quad_BL', 'quad_TR', 'quad_BR',
                'cpu_base', 'table_prg_offset', 'evidence'])
    for g in range(16):
        b = tile_base_alt(g)
        cpu0 = 0x8000 + ((DA50[g % 4] - 0x80) * 0x100)
        for i, rec in enumerate(dump_table(b)):
            w.writerow([g, i] + rec + [hex(cpu0 + i * 4),
                                       b + i * 4,
                                       'alt path: 属性位清 0 时跳过 $D9C4 +$03'])

with open(os.path.join(OUT, 'attr-table.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['group_1D', 'tile_index', 'attr_TL', 'attr_BL', 'attr_TR', 'attr_BR',
                'cpu_base', 'table_prg_offset', 'evidence'])
    for g in range(16):
        b = attr_base(g)
        cpu0 = 0x8000 + ((DA50[g % 4] - 0x80) * 0x100) + 0x800
        for i, rec in enumerate(dump_table(b)):
            w.writerow([g, i] + rec + [hex(cpu0 + i * 4),
                                       b + i * 4,
                                       'attr table @$8800 主路径; 象限调色板/优先级属性'])

# ---------------- 4) 事件指针表 ----------------
print('[4] 事件指针表 3×256 ...')
EV_BASE = 0x34 * 0x2000 + 0x10 + 0x1000            # bank0x34 CPU $8000 → 但 $6500 在页 0x26
EV_BANKS = {'$6500': 0x65000, '$8800': 0x6C000 + 0x800, '$8840': 0x6C000 + 0x840}
with open(os.path.join(OUT, 'event-ptr-tables.csv'), 'w', newline='') as fh:
    w = csv.writer(fh)
    w.writerow(['table_cpu', 'index', 'lo_byte', 'hi_byte', 'pointer_cpu',
                'prg_offset', 'evidence'])
    for name, base in EV_BANKS.items():
        # 指针存于 bank0x34 的 CPU $6500/$8800/$8840: prg = 0x34*0x2000+0x10+(cpu-0x8000)
        pbase = 0x34 * 0x2000
        cpu = int(name.replace('$', ''), 16)
        off = pbase + (cpu - 0x8000)
        for i in range(256):
            lo = PRG[off + i * 2]
            hi = PRG[off + i * 2 + 1]
            ptr = lo | (hi << 8)
            w.writerow([name, i, lo, hi, ptr,
                        off + i * 2,
                        '$D9EF LDA #$34 JSR $C6E5; $D9F6/$D9FB/$DA00 LDA $6500,$8800,$8840,Y ($1F=idx)'])

# ---------------- 5) ASCII 总览 ----------------
print('[5] ASCII 总览 ...')
order = []
seen = {}
chars = '0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ!@#$%^&*()[]{}<>?/'
for D, F, b, tb, off in grid:
    k = (tb, b)
    if k not in seen:
        seen[k] = chars[len(seen) % len(chars)]
    order.append((D, F, seen[k]))

lines = [[] for _ in range(NCOL)]
for D, F, c in order:
    lines[D].append(c)
with open(os.path.join(OUT, 'world-overview.txt'), 'w') as fh:
    fh.write('世界地图块总览 128 列(0D) × 32 行(0F)，同字符=同 (tile_bank, block_index)\n')
    fh.write('列优先: col*64 + row*2; bank0x32 CPU$9000\n\n')
    for D in range(NCOL):
        fh.write('%3d %s\n' % (D, ''.join(lines[D])))

print('\n块总数(唯一 (bank,idx)):', len([k for k in blocks if k != 'used']))
print('tile_bank 分布:', dict(sorted(((hex(k), v) for k, v in zones.items()), key=lambda x: x[0])))
print('输出目录:', OUT)