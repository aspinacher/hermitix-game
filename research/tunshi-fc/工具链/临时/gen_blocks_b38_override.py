# B9 数据补全：生成 blocks-128B-0x38-override.csv
# 依据：地图域核查 B9 —— tile_bank=0x36 的 25 格在 $6320 覆写表（file 0x65330+idx）25/25 非零，
#       运行时块数据改从 bank 0x38 读；blocks-128B.csv 只有 0x36 视图（1041 行中无 0x38 行）。
# 本脚本按 blocks-128B.csv 同 schema 导出这 23 个唯一块的 bank 0x38 运行时视图，并逐字节回验 ROM。
import csv

BASE = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = BASE + 'blocks-128B-0x38-override.csv'
OVERRIDE_TBL = 0x65330  # $6320 表（bank0x32），+block_index

rom = open(ROM, 'rb').read()

cells = [(int(r['col_0D']), int(r['row_0F']), int(r['block_index']))
         for r in csv.DictReader(open(BASE + 'world-grid.csv', encoding='utf-8'))
         if int(r['tile_bank_8kb']) == 0x36]

need = sorted({b for _, _, b in cells})
use_cols = {b: sorted({c for c, _, bb in cells if bb == b}) for b in need}
use_rows = {b: sorted({r for _, r, bb in cells if bb == b}) for b in need}

hdr = ['tile_bank_8kb', 'block_index', 'block_prg_offset', 'tile_idx_64_x8',
       'attr_bytes_64_x8', 'used_by_cols', 'used_by_rows', 'evidence']

rows = []
for b in need:
    off = 0x38 * 0x2000 + b * 64 + 0x10          # bank 0x38 = 十进制 56，PRG 文件偏移（含 iNES 头）
    prg = 0x38 * 0x2000 + b * 64                  # CSV 口径（无表头）
    data = rom[off:off + 128]
    assert len(data) == 128
    ov = rom[OVERRIDE_TBL + b]
    assert ov != 0, 'override entry zero for block %d' % b
    rows.append({
        'tile_bank_8kb': 0x38,
        'block_index': b,
        'block_prg_offset': prg,
        'tile_idx_64_x8': ' '.join('%02X' % x for x in data[:64]),
        'attr_bytes_64_x8': ' '.join('%02X' % x for x in data[64:]),
        'used_by_cols': ' '.join(str(c) for c in use_cols[b]),
        'used_by_rows': ' '.join(str(r) for r in use_rows[b]),
        'evidence': 'runtime override: $6320[%d]=$%02X nonzero @%06X -> bank 0x38 '
                    '(blocks-128B.csv holds 0x36 view only); ROM byte-verified' % (b, ov, off),
    })

with open(OUT, 'w', newline='', encoding='utf-8-sig') as f:
    w = csv.DictWriter(f, fieldnames=hdr)
    w.writeheader()
    w.writerows(rows)

# ---- 回验：新 CSV 逐字节对 ROM ----
bad = 0
for r in csv.DictReader(open(OUT, encoding='utf-8-sig')):
    b = int(r['block_index'])
    off = 0x38 * 0x2000 + b * 64 + 0x10
    if (r['tile_idx_64_x8'].replace(' ', '').lower() != rom[off:off + 64].hex()
            or r['attr_bytes_64_x8'].replace(' ', '').lower() != rom[off + 64:off + 128].hex()):
        bad += 1
print('wrote', OUT, 'rows:', len(rows), 'byte-verify mismatches:', bad)