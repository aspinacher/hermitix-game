# audit_maps override check: tile_bank=0x36 cells vs $6320 override table (PRG 0x65330)
import csv
base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'), 'rb').read()

cells36 = [(int(r['col_0D']), int(r['row_0F']), int(r['block_index']))
           for r in csv.DictReader(open(base + 'world-grid.csv', encoding='utf-8'))
           if int(r['tile_bank_8kb']) == 0x36]
print('cells with tile_bank=0x36:', len(cells36))
ov = [rom[0x65330 + bi] for _, _, bi in cells36]
print('override table @0x65330 nonzero count:', sum(1 for v in ov if v != 0), '/', len(ov))
print('sample (col,row,block,ov_val):', [(c, r, b, rom[0x65330 + b]) for c, r, b in cells36[:8]])
# blocks csv entries for bank 54 and 38
blk54 = [(int(r['block_index'])) for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8')) if int(r['tile_bank_8kb']) == 0x36]
blk56 = [(int(r['block_index'])) for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8')) if int(r['tile_bank_8kb']) == 0x38]
print('blocks-128B rows bank0x36:', len(blk54), 'bank0x38(56):', len(blk56))
# compare 0x36 dump vs 0x38 bank for first such block
b = cells36[0][2]
d36 = rom[0x36 * 0x2000 + b * 64 + 0x10: 0x36 * 0x2000 + b * 64 + 0x10 + 8]
d38 = rom[0x38 * 0x2000 + b * 64 + 0x10: 0x38 * 0x2000 + b * 64 + 0x10 + 8]
print('block %d: bank0x36 first8=%s bank0x38 first8=%s' % (b, d36.hex(' '), d38.hex(' ')))

# attr value range
vals = []
for r in csv.DictReader(open(base + 'attr-table.csv', encoding='utf-8')):
    vals += [int(r['attr_TL']), int(r['attr_BL']), int(r['attr_TR']), int(r['attr_BR'])]
print('attr values min=%d max=%d' % (min(vals), max(vals)), 'has<0x80:', any(v < 0x80 for v in vals))

# group counts
for f in ['tile-table.csv', 'tile-table-alt.csv', 'attr-table.csv']:
    gs = {}
    for r in csv.DictReader(open(base + f, encoding='utf-8')):
        gs[int(r['group_1D'])] = gs.get(int(r['group_1D']), 0) + 1
    print(f, 'groups:', len(gs), 'entries/group set:', set(gs.values()))

# event-records high-index verification
er = list(csv.DictReader(open(base + 'event-records.csv', encoding='utf-8')))
for i in [64, 100, 200, 255]:
    p = int(er[i]['ptr_cpu'])
    f = p - 0x8000 + 0x34 * 0x2000 + 0x10
    got = rom[f:f + 12].hex(' ')
    want = er[i]['record_bytes_32'][:35].replace(' ', '').lower()
    print('event%d ptr=%04X rom=%s csv_match=%s' % (i, p, got, got[: len(want)] == want))