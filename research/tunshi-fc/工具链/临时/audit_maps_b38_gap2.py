# B9 收口（修正切片上界笔误后重跑）：0x36 格 -> bank0x38 运行时视图缺口确认
import csv

base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'), 'rb').read()


def blk_bytes(bank, idx, n=128):
    off = bank * 0x2000 + idx * 64 + 0x10
    return rom[off:off + n]


cells36 = [(int(r['col_0D']), int(r['row_0F']), int(r['block_index']))
           for r in csv.DictReader(open(base + 'world-grid.csv', encoding='utf-8'))
           if int(r['tile_bank_8kb']) == 0x36]
blk = {(int(r['tile_bank_8kb']), int(r['block_index']))
       for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8'))}
have38 = {b for (t, b) in blk if t == 0x38}
need = sorted({b for _, _, b in cells36})
gap = [b for b in need if b not in have38]
print('0x36 格数:', len(cells36), '唯一 block:', len(need))
print('CSV 已有 0x38 行 block 数:', len(have38))
print('CSV 缺失 0x38 行的 block:', gap)
print('override 表 25/25 非零:', all(rom[0x65330 + b] != 0 for b in need))
diff = []
same = []
for b in need:
    if blk_bytes(0x36, b) != blk_bytes(0x38, b):
        diff.append(b)
    else:
        same.append(b)
print('0x36/0x38 视图: 相同', len(same), '不同', len(diff), diff)
z36 = [b for b in need if blk_bytes(0x36, b).strip(b'\x00') == b'']
z38 = [b for b in need if blk_bytes(0x38, b).strip(b'\x00') == b'']
print('0x36 视图全零块:', z36)
print('0x38 视图全零块:', z38)
rows = {(int(r['tile_bank_8kb']), int(r['block_index'])): r
        for r in csv.DictReader(open(base + 'blocks-128B.csv', encoding='utf-8'))}
ok36 = sum(1 for b in need
           if rows[(0x36, b)]['tile_idx_64_x8'].replace(' ', '').lower() == blk_bytes(0x36, b).hex())
ok38 = sum(1 for b in need
           if rows[(0x36, b)]['tile_idx_64_x8'].replace(' ', '').lower() == blk_bytes(0x38, b).hex())
print('CSV(0x36行) 与 ROM 0x36 视图一致:', ok36, '/', len(need), '；与 0x38 视图一致:', ok38)