# audit_maps: read-only cross-verification of 数据表/maps/*.csv against ROM bytes
import csv
from collections import Counter

base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'), 'rb').read()

# 1) world-grid spot checks
wg = {}
for r in csv.DictReader(open(base + 'world-grid.csv', encoding='utf-8')):
    wg[(int(r['col_0D']), int(r['row_0F']))] = (int(r['block_index']), int(r['tile_bank_8kb']), int(r['file_offset']))
print('world-grid rows:', len(wg))
for c, f in [(0, 0), (5, 3), (100, 20), (127, 31), (17, 9), (96, 0)]:
    off = 0x65010 + c * 64 + f * 2
    b, t = rom[off], rom[off + 1]
    csvv = wg[(c, f)]
    print('grid(%d,%d): ROM=(%d,%d) CSV=%s csvfileoff=%d match=%s offmatch=%s' %
          (c, f, b, t, csvv[:2], csvv[2], (b == csvv[0] and t == csvv[1]), off == csvv[2]))

# 2) block spot checks
print('--- blocks-128B ---')
for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8')):
    key = (r['tile_bank_8kb'], r['block_index'])
    if key in [('4', '44'), ('4', '45'), ('54', '24')]:
        tb, bi = int(r['tile_bank_8kb']), int(r['block_index'])
        off = tb * 0x2000 + bi * 64 + 0x10
        data = rom[off:off + 128]
        csvhex = r['tile_idx_64_x8'].replace(' ', '').lower()
        ok = data[:16].hex() == csvhex[:32]
        print('block(tb%d,idx%d) off=0x%X ROM16=%s match_first16=%s' % (tb, bi, off, data[:16].hex(' '), ok))

# 3) tile-table spot checks
tt = {}
for r in csv.DictReader(open(base + 'tile-table.csv', encoding='utf-8')):
    tt[(int(r['group_1D']), int(r['tile_index']))] = [int(r['quad_TL']), int(r['quad_BL']), int(r['quad_TR']), int(r['quad_BR'])]
print('tile-table rows:', len(tt))
DA50 = [0x80, 0x8D, 0x9A, 0xA7] * 4
DA60 = [0x1E] * 4 + [0x20] * 4 + [0x22] * 4 + [0x24] * 4
print('DA50 check:', rom[0x9DA60:0x9DA70].hex() == bytes(DA50).hex(), 'DA60 check:', rom[0x9DA70:0x9DA80].hex() == bytes(DA60).hex())
for g, idx in [(0, 0), (0, 1), (0, 255), (7, 10), (15, 200)]:
    f = DA60[g] * 0x2000 + ((DA50[g] - 0x80) * 0x100) + 0x300 + 0x10 + idx * 4
    romv = list(rom[f:f + 4])
    print('tile g%d idx%d file0x%X ROM=%s CSV=%s match=%s' % (g, idx, f, romv, tt[(g, idx)], romv == tt[(g, idx)]))

alt = {}
for r in csv.DictReader(open(base + 'tile-table-alt.csv', encoding='utf-8')):
    alt[(int(r['group_1D']), int(r['tile_index']))] = [int(r['quad_TL']), int(r['quad_BL']), int(r['quad_TR']), int(r['quad_BR'])]
g0a = DA60[0] * 0x2000 + ((DA50[0] - 0x80) * 0x100) + 0x10
print('alt g0 idx0 file0x%X ROM=%s CSV=%s' % (g0a, list(rom[g0a:g0a + 4]), alt[(0, 0)]))
g0attr = DA60[0] * 0x2000 + 0x800 + 0x10
print('attr g0 idx0 file0x%X ROM=%s' % (g0attr, list(rom[g0attr:g0attr + 4])))

# 4) tile coverage vs §5.3 claim
allv = set(v for q in list(tt.values()) + list(alt.values()) for v in q)
print('distinct quad tile ids (main+alt):', len(allv), 'min', hex(min(allv)), 'max', hex(max(allv)))
claim = {0x00, 0x0A, 0x22} | set(range(0xD0, 0xD6)) | set(range(0xD8, 0xDB))
allzero = [v for v in sorted(allv) if all(b == 0 for b in rom[0x37210 + v * 16:0x37210 + v * 16 + 16])]
print('ids whose boot CHR (0x37200+id*16) all-zero:', [hex(v) for v in allzero], 'count', len(allzero))
print('claim set == all-zero set:', set(allzero) == claim)

# 5) event pointer truth from ROM bank 0x34
lo = rom[0x68810:0x68910]
hi = rom[0x68850:0x68950]
ptrs = [(hi[i] << 8) | lo[i] for i in range(256)]
cnt = Counter(ptrs)
print('true event ptr range: %04X-%04X distinct=%d most_shared=%s' %
      (min(ptrs), max(ptrs), len(cnt), [(hex(p), n) for p, n in cnt.most_common(3)]))
er = list(csv.DictReader(open(base + 'event-records.csv', encoding='utf-8')))
mism = [(r['event_idx_1F'], r['ptr_cpu'], hex(ptrs[int(r['event_idx_1F'])])) for r in er if int(r['ptr_cpu']) != ptrs[int(r['event_idx_1F'])]]
print('event-records ptr mismatches vs true formula:', len(mism), mism[:10])
for i in [0, 1, 2]:
    p = ptrs[i]
    f = p - 0x8000 + 0x34 * 0x2000 + 0x10
    print('event%d true ptr %04X file0x%X bytes=%s csv=%s' % (i, p, f, rom[f:f + 12].hex(' '), er[i]['record_bytes_32'][:35]))

# 6) marker table $6500
mk = rom[0x66510:0x66610]
print('marker $6500 distinct values:', sorted(set(mk)), 'first32:', mk[:32].hex(' '))

# 7) event-ptr-tables structure: implied byte coverage
rows = list(csv.DictReader(open(base + 'event-ptr-tables.csv', encoding='utf-8')))
for t in ['$6500', '$8800', '$8840']:
    s = [r for r in rows if r['table_cpu'] == t]
    offs = [int(r['prg_offset']) for r in s]
    print(t, 'rows=%d first_off=%d last_off=%d span=%d bytes (table is 256B)' % (len(s), offs[0], offs[-1], offs[-1] - offs[0] + 2))