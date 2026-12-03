# -*- coding: utf-8 -*-
# audit_num_07（lead 接管补证）：数值域收口三缺口
#  1. 兵法表区间2 读到 40 条 x 20B = 800B，重算 stride 17/20 自对齐 + 末条 dump
#  2. 兵法表区间1 20B/条首字段（ID）值域直方图，核对文档声明 60-127/60-79
#  3. "bank31 页38"四解读逐一回验列传 256x14B（全零记录/字形号密度）
#  4. file 0x68E30-0x68E90 邻域全景
#  5. name-pool 页37 前段 glyph 18-1D 频次（交叉未判字形上下文清单）
#  6. characters.csv 正本 schema 确认
import csv
import io
from collections import Counter

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
ROOT = 'D:/workspace/hermitix-game/research/tunshi-fc'
d = open(ROM, 'rb').read()

ident = {}
for r in csv.DictReader(io.open(ROOT + '/数据表/角色/glyph-table.csv', encoding='utf-8-sig')):
    g = int(r['glyph_id_dec'])
    ident[g] = r['hanzi_worker'] or r['hanzi_myread'] or r['hanzi_old_fontmap'] or ''


def dec(bs):
    out = []
    for b in bs:
        if b in (0x00, 0xFF, 0xFE):
            out.append('.')
        else:
            h = ident.get(b, '')
            out.append(h if h else '<g%02X>' % b)
    return ''.join(out)


def f8(page, cpu):
    """8KB 页 page -> file offset（cpu $8000-$9FFF）"""
    return page * 0x2000 + (cpu - 0x8000) + 0x10


print('=== 1. 兵法表区间2 $9D32 起 800B（40 条 x 20B 假设）===')
off2 = f8(0x17, 0x9D32)
r2 = d[off2:off2 + 800]
for stride in (17, 20):
    same = sum(1 for i in range(len(r2) - stride) if r2[i] == r2[i + stride])
    print('  stride %2d 自对齐 %.1f%% (800B)' % (stride, 100.0 * same / (len(r2) - stride)))
print('  末 2 条（20B/条）：')
for i in (38, 39):
    b = r2[i * 20:(i + 1) * 20]
    print('   rec%-2d %s' % (i, b.hex(' ')))

print()
print('=== 2. 兵法表区间1 400B 按 20B/条：首字段 ID 值域 ===')
off1 = f8(0x17, 0x9BA2)
r1 = d[off1:off1 + 400]
ids = [r1[i * 20] for i in range(20)]
print('  IDs:', ' '.join('%02X' % x for x in ids))
print('  值域: %d..%d ; 在 60-127(0x3C-0x7F) 内条数: %d/20'
      % (min(ids), max(ids), sum(1 for x in ids if 0x3C <= x <= 0x7F)))
c = Counter(ids)
print('  top:', c.most_common(6))

print()
print('=== 3. "bank31 页38"四解读回验列传 256x14B ===')
cands = {
    'A1 8KB页0x1F 开头 4KB': 0x1F * 0x2000 + 0x10,
    'A2 8KB页0x1F 尾段 4KB': 0x1F * 0x2000 + 0x10 + 0x1000,
    'B1 16KBbank31 file 0x7C000': 0x7C000 + 0x10,
    'B2 16KBbank31 file 0x7C000+0x2000': 0x7C000 + 0x10 + 0x2000,
    'C  PRG 0x68E40 -> file 0x68E50': 0x68E50,
    'C2 PRG 0x68E40 -> file 0x68E50-0x100': 0x68E40,
}
for name, base in cands.items():
    seg = d[base:base + 256 * 14]
    nz = sum(1 for i in range(256) if seg[i * 14:(i + 1) * 14].strip(b'\x00'))
    fam = sum(1 for i in range(256) if sum(1 for b in seg[i * 14:(i + 1) * 14] if b in ident) >= 11)
    print('  %-34s 前14B=%s -> %s | 非零条 %d | 已知字形>=11/条 %d'
          % (name, seg[:14].hex(' '), dec(seg[:14]), nz, fam))

print()
print('=== 4. file 0x68E30-0x68E90 邻域全景（32B/行）===')
for s in range(0x68E30, 0x68E90, 32):
    print('  0x%X: %s' % (s, d[s:s + 32].hex(' ')))

print()
print('=== 5. name-pool 页37 前段 glyph 频次（交叉 g18-g1D）===')
rows = list(csv.DictReader(io.open(ROOT + '/数据表/角色/name-pool.csv', encoding='utf-8-sig')))
gc = Counter()
for r in rows:
    for h in r['glyph_hex_from_0E'].split():
        if h:
            gc[int(h, 16)] += 1
for g in range(0x18, 0x1E):
    print('  g%02X (%s): %d 次' % (g, ident.get(g, '?'), gc.get(g, 0)))
print('  池总行数:', len(rows), '; payload 字形号 top10:', ['%02X:%d' % (k, v) for k, v in gc.most_common(10)])

print()
print('=== 6. characters.csv 正本 schema ===')
rows2 = list(csv.DictReader(io.open(ROOT + '/数据表/数值/characters.csv', encoding='utf-8-sig')))
print('  列:', list(rows2[0].keys()))
print('  行数:', len(rows2), '; domain=%s status=%s' % (rows2[0]['domain'], rows2[0]['status']))
print('  confidence:', rows2[0]['confidence'])