# B3 诊断：从 glyph-table.csv 实读注释列乱码串，实测可逆变换
import csv

P = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv'
rows = list(csv.DictReader(open(P, encoding='utf-8-sig')))


def probe(s):
    outs = {}
    for name, fn in (
            ('utf8->gbk', lambda x: x.encode('utf-8').decode('gbk', errors='replace')),
            ('gbk->utf8', lambda x: x.encode('gbk', errors='replace').decode('utf-8', errors='replace')),
            ('latin1->gbk', lambda x: x.encode('latin-1', errors='replace').decode('gbk', errors='replace')),
    ):
        try:
            outs[name] = fn(s)
        except Exception as e:
            outs[name] = 'ERR:' + str(e)[:40]
    return outs


# 抽 3 个 agree_sources 非 ASCII 的样本 + 1 个 conflict + 1 个 note
n = 0
for r in rows:
    v = r['agree_sources']
    if v and any(ord(c) > 127 for c in v) and n < 3:
        n += 1
        print('row', r['glyph_id_hex'], 'agree_sources raw:', repr(v))
        for k, o in probe(v).items():
            print('    ', k, '->', repr(o))
        print('     note raw:', repr(r['note'][:60]))
        for k, o in probe(r['note'][:60]).items():
            print('    note', k, '->', repr(o))
    if n >= 3:
        break