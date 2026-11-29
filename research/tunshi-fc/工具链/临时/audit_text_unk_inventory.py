# C1 部分推进：44 个未判读字形（U39+X5）的文本上下文清单
# 目的：为后续判读提供「出现语境」证据带（记录槽位/相邻已知字形/出现频次），不改变任何既有数据。
import csv
import io
from collections import Counter, defaultdict

ROOT = 'D:/workspace/hermitix-game/research/tunshi-fc'
gt = list(csv.DictReader(io.open(ROOT + '/数据表/角色/glyph-table.csv', encoding='utf-8-sig')))
ident = {}
conf = {}
for r in gt:
    g = int(r['glyph_id_dec'])
    h = r['hanzi_worker'] or r['hanzi_myread'] or r['hanzi_old_fontmap'] or ''
    ident[g] = h
    conf[g] = r['confidence']
# 未判读定义（与核查报告 A4/C1 一致）：confidence ∈ {U, X}
unknown = sorted(g for g in range(256) if conf[g] in ('U', 'X'))
print('未判读字形（confidence U/X）%d 个: %s' % (len(unknown), ' '.join('%02X' % g for g in unknown)))

# 语境 1：pg36-37-records.csv 256 指针项的名字槽（6 字形号）
occ = Counter()
ctx = defaultdict(list)
recs = list(csv.DictReader(io.open(ROOT + '/数据表/文本/pg36-37-records.csv', encoding='utf-8-sig')))
for r in recs:
    slot = r['glyph_slot6_hex'].strip()
    if not slot:
        continue
    ids = [int(x, 16) for x in slot.split()]
    for i, g in enumerate(ids):
        if g in unknown:
            occ[g] += 1
            neighbors = []
            for j in (i - 1, i + 1):
                if 0 <= j < len(ids):
                    gj = ids[j]
                    neighbors.append(ident[gj] if ident[gj] else '<g%02X>' % gj)
            ctx[g].append((r['run_id'], i, '/'.join(neighbors)))

print('\n按名字槽出现频次（top）:')
for g, n in occ.most_common(12):
    print('  g%02X x%-3d 例: %s' % (g, n, '; '.join('run%s@%s[%s]' % c for c in ctx[g][:3])))

# 语境 2：全记录字节域出现次数（full_record_hex）
occ_full = Counter()
for r in recs:
    fr = r['full_record_hex'].strip()
    if not fr:
        continue
    ids = [int(x, 16) for x in fr.split()]
    for g in ids:
        if g in unknown:
            occ_full[g] += 1
print('未判字形在全记录字节域的出现分布:', dict(occ_full.most_common(8)) or '无')

# 语境 2：name-pool.csv / hanzi-to-glyph.csv 是否覆盖这些字形号
pool = list(csv.DictReader(io.open(ROOT + '/数据表/角色/name-pool.csv', encoding='utf-8-sig')))
print('\nname-pool.csv 列:', list(pool[0].keys())[:6], '行数', len(pool))
h2g = list(csv.DictReader(io.open(ROOT + '/数据表/角色/hanzi-to-glyph.csv', encoding='utf-8-sig')))
print('hanzi-to-glyph.csv 列:', list(h2g[0].keys())[:6], '行数', len(h2g))

# 落盘清单供后续判读
with io.open(ROOT + '/调查档案/未判字形上下文清单_20261129.csv', 'w', encoding='utf-8-sig', newline='') as f:
    w = csv.writer(f)
    w.writerow(['glyph_hex', 'slot_occurrences', 'example_run', 'slot_pos', 'neighbors'])
    for g in unknown:
        ex = ctx[g][:5] or [('', '', '')]
        for run, pos, nb in ex:
            w.writerow(['%02X' % g, occ[g], run, pos, nb])
print('\nwrote 调查档案/未判字形上下文清单_20261129.csv')
print('出现在名字槽的未知字形数: %d / 44' % len(occ))