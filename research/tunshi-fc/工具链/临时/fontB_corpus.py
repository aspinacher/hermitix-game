# -*- coding: utf-8 -*-
"""字库记录语料库构建 + 字库B 跨库精确匹配 (只读 ROM，只写输出 CSV/MD)"""
import csv, os, json, hashlib, collections

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
OUT_DIR = _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__)))  # research/tunshi-fc/（旧项目根已更名 research/tunshi-fc，自定位防再断）
data = open(ROM, 'rb').read()
assert len(data) == 16 + 640 * 1024, len(data)
print('ROM size', len(data), 'PRG', hex(16))

def rd(off, n=32):
    return data[off:off + n]

# ---------- 语料库来源定义 ----------
# A: 主字库 A
MAIN_A_BASE = 0x1D810
MAIN_A_N = 256
# B: 字库 B (页66 记录块)
FONTB_BASE = 0x84210
FONTB_N = 160
# C: pages 65-75 全部 0x20 步长 32B 块
PAGES_RANGE = (0x82010, 0x97FFF)
# D: 已知标题/对话记录
KNOWN = {
    0x3FA10: '請(标题)', 0x3FA30: '輸(标题)', 0x3FAF0: '入(标题)',
    0x3FB10: '你(标题)', 0x3FB30: '的(标题)', 0x3FB50: '記(标题)',
    0x3FB70: '錄(标题)', 0x3FB90: '碼(标题)',
    0x83370: '标题副本', 0x96650: '标题副本', 0x84390: '标题副本',
    0x88510: '标题副本', 0x82930: '标题副本', 0x84350: '标题副本',
    0x84730: '标题副本',
}
FONTB_GT = {0x09:'登',0x0A:'記',0x0B:'錄',0x0C:'入',0x29:'录',0x4F:'返',
            0x50:'回',0x51:'继',0x52:'续',0x53:'終',0x54:'止'}

def page_of(off):
    return (off - 0x10) // 0x2000

# ---------- 建立索引 ----------
# index: bytes32 -> list of (offset, source, label)
index = collections.defaultdict(list)

def add(off, source, label):
    b = rd(off, 32)
    if len(b) != 32:
        return
    index[b].append((off, source, label))

# A
for i in range(MAIN_A_N):
    add(MAIN_A_BASE + i * 32, 'A', 'main-A id 0x%02X' % i)
# B
for i in range(FONTB_N):
    add(FONTB_BASE + i * 32, 'B', 'fontB id 0x%02X' % i)
# C pages 65-75
lo, hi = PAGES_RANGE
n_blocks = (hi - lo + 1) // 32
for k in range(n_blocks):
    off = lo + k * 32
    add(off, 'C', 'pages65-75 block @0x%05X (p%d)' % (off, page_of(off)))
# D known
for off, lab in KNOWN.items():
    add(off, 'D', lab)

print('index entries: %d distinct 32B records' % len(index))
blank = sum(1 for b in index if b == b'\x00' * 32)
print('blank records distinct:', blank)

# ---------- 统计 C 区非空块 ----------
nonblank_offsets = [o for o in range(lo, hi - 32, 32) if rd(o, 32) != b'\x00' * 32]
print('C 区非空块数:', len(nonblank_offsets))

# ---------- 主库A 读数表 ----------
gt_rows = list(csv.DictReader(open(os.path.join(OUT_DIR, '数据表/角色/glyph-table.csv'), encoding='utf-8')))
print('glyph-table rows', len(gt_rows))

# ---------- 字库B 匹配 ----------
def conf_rank(c):
    return {'H': 3, 'M': 2, 'L': 1}.get(c, 0)

results = []
for i in range(FONTB_N):
    off = FONTB_BASE + i * 32
    b = rd(off, 32)
    hits = index.get(b, [])
    others = [h for h in hits if h[0] != off]
    a_ids = [int(h[1].split()[-1], 16) for h in others if h[1] == 'B'.replace('B', 'A')]
    # A label 形如 'main-A id 0xNN'
    a_ids = []
    b_ids = []
    c_hits = []
    d_hits = []
    for (o, s, lab) in others:
        if s == 'A':
            a_ids.append(int(lab.split()[-1], 16))
        elif s == 'B':
            b_ids.append(o)
        elif s == 'C':
            c_hits.append(o)
        elif s == 'D':
            d_hits.append((o, lab))
    results.append(dict(id=i, off=off, nbytes=b, hits_all=len(hits), others=others,
                        a_ids=len(a_ids) and a_ids or ([], a_ids)[1], n_a=len(a_ids),
                        n_b=len(b_ids), n_c=len(c_hits), n_d=len(d_hits),
                        c_hits=c_hits, d_hits=d_hits, a_ids_list=a_ids, b_ids_list=b_ids))

print('=== 字库B 匹配统计 ===')
print('有非自身命中的 id 数:', sum(1 for r in results if r['others']))
print('命中主库A的 id 数:', sum(1 for r in results if r['n_a']))
print('命中已知记录的 id 数:', sum(1 for r in results if r['n_d']))
print('命中其它 B id 的 id 数:', sum(1 for r in results if r['n_b']))
print('命中 C 区其它位置的 id 数:', sum(1 for r in results if r['n_c']))
print('全空(无匹配) id 数:', sum(1 for r in results if not r['others']))

json.dump([{'id': r['id'], 'off': hex(r['off']), 'n_a': r['n_a'], 'n_b': r['n_b'],
            'n_c': r['n_c'], 'n_d': r['n_d'],
            'a_ids': [hex(x) for x in r['a_ids_list']],
            'c': [hex(x) for x in r['c_hits'][:40]],
            'd': [[hex(o), l] for o, l in r['d_hits']]} for r in results],
          open(os.path.join(OUT_DIR, '工具链/临时/fontB_match_raw.json'), 'w'), ensure_ascii=False, indent=1)
print('wrote raw json')