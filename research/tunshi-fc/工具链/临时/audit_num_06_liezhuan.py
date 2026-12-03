# audit_num_06（lead 接管）：名将列传定位 + BanG1NIN& 传说串 + 兵法表命名交叉验证
import csv
import io

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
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
            out.append('·')
            continue
        h = ident.get(b, '')
        out.append(h if h else '<%02X>' % b)
    return ''.join(out)


def known_ratio(bs):
    ks = sum(1 for b in bs if b not in (0, 0xFF, 0xFE) and ident.get(b))
    return ks


# ---- 1. 张角/公孙瓚 的字形号（glyph-table 三角色合并身份）----
by_hanzi = {}
for g, h in ident.items():
    if h and h not in by_hanzi:
        by_hanzi[h] = g
    elif h:
        pass
for g, r in enumerate(range(256)):
    pass


def gid(ch):
    for g in range(256):
        h = ident.get(g, '')
        if h == ch:
            return g
    return None


targets = '張角公孫瓚'
ids = {c: gid(c) for c in targets}
print('字形号:', {c: ('%02X' % v if v is not None else None) for c, v in ids.items()})
if all(v is not None for v in ids.values()):
    seq = bytes(ids[c] for c in '張角')
    i = d.find(seq)
    print('「張角」字节序列 %s -> %s' % (seq.hex(' '), 'file 0x%X' % i if i >= 0 else '未命中'))
    seq2 = bytes(ids[c] for c in '公孫瓚')
    i2 = d.find(seq2)
    print('「公孫瓚」字节序列 -> %s' % ('file 0x%X' % i2 if i2 >= 0 else '未命中'))

# ---- 2. 全 PRG 扫 14B 名录型记录带：连续 >=60 条、每条已知字形 >=7 ----
best = []
off = 0x10
while off < len(d) - 60 * 14:
    ids = d[off:off + 14]
    if known_ratio(ids) >= 11 and 0 not in ids[:6] and 0xFF not in ids:
        # 向后延伸
        n = 0
        p = off
        while p + 14 <= len(d) and known_ratio(d[p:p + 14]) >= 11:
            n += 1
            p += 14
        if n >= 60:
            best.append((off, n))
            off = p
            continue
    off += 14
print('14B 名录型记录带候选（连续>=60条 且每条已知字形>=11）:')
for o, n in best[:10]:
    print('  file 0x%X 条数 %d 首条 %s -> %s' % (o, n, d[o:o + 14].hex(' '), dec(d[o:o + 14])))
    print('     次条 %s -> %s' % (d[o + 14:o + 28].hex(' '), dec(d[o + 14:o + 28])))

# ---- 3. BanG1NIN& 传说串：原文字节 / 字形号两种解读 ----
pat = bytes.fromhex('41E64542616E49314E494E26')
print('传说串原文序列: 未命中' if d.find(pat) < 0 else 'file 0x%X' % d.find(pat))
ids = [0x41, 0xE6, 0x45, 0x42, 0x61, 0x6E, 0x49, 0x31, 0x4E, 0x49, 0x4E, 0x26]
print('按字形号解读:', dec(bytes(ids)))
print('按字形号序列搜索:', 'file 0x%X' % d.find(bytes(ids)) if d.find(bytes(ids)) >= 0 else '未命中')
# 子序列检索（可能被其他字节打断）
for sub in (bytes([0x41, 0xE6, 0x45, 0x42]), bytes([0x61, 0x6E, 0x49, 0x31]), bytes([0x4E, 0x49, 0x4E, 0x26])):
    p = d.find(sub)
    print('  子序列 %s -> %s' % (sub.hex(' '), 'file 0x%X' % p if p >= 0 else '未命中'))