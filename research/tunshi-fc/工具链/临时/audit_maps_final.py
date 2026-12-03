# audit_maps final checks: read-only
import csv, struct, os
base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'), 'rb').read()

cells = {(int(r['tile_bank_8kb']), int(r['block_index'])) for r in csv.DictReader(open(base + 'world-grid.csv', encoding='utf-8'))}
print('grid cells: 4096 distinct (tile_bank,block_index):', len(cells))
blk = {(int(r['tile_bank_8kb']), int(r['block_index'])) for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8'))}
print('blocks-128B rows:', len(blk), 'covers all grid blocks:', cells <= blk)

lo = rom[0x68810:0x68910]
hi = rom[0x68850:0x68950]
ptrs = [(hi[i] << 8) | lo[i] for i in range(256)]
out = [(i, hex(p)) for i, p in enumerate(ptrs) if not (0x8880 <= p <= 0x8B96)]
print('ptrs outside doc claim range:', len(out), out[:14])

for f in ['world-map-overview.png', 'world-map-zones.png', 'world-map-detail_16_00.png', 'world-map-detail_106_00.png']:
    p = 'D:/workspace/hermitix-game/research/tunshi-fc/素材库/maps/' + f
    if os.path.exists(p):
        d = open(p, 'rb').read(33)
        w, h = struct.unpack('>II', d[16:24])
        print(f, 'exists', w, 'x', h)
    else:
        print(f, 'MISSING')

for f in ['map-blocks.csv', 'map-grid.csv', 'tile-code-map.csv']:
    p = base + f
    with open(p, encoding='utf-8') as fh:
        h = fh.readline().strip()
        n = sum(1 for _ in fh) + 1
    print(f, 'lines', n, 'header:', h[:160])

zc = list(csv.DictReader(open(base + 'map-bank-zones.csv', encoding='utf-8')))
print('zone csv banks:', [(r['tile_bank_8kb'], r['col_range']) for r in zc])