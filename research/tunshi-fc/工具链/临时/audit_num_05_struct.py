# audit_num_05（lead 接管）：数值域结构核查
#  A. 兵法表 bank0x17 $9BA2/$9D32：步长与条数定案（角色方案 §7：20+40 条，ID+8B名+8B参数【半实证】）
#  B. 名将列传 bank31 页38 PRG 0x68E40：256 条×14B 回验 + 序列实证（张角→公孙瓒）+ 空记录
#  C. "BanG1NIN&" 传说串定位
#  D. characters.csv 四段默认数据标签错位复核（03 脚本已发现）
import csv
import io

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
ROOT = 'D:/workspace/hermitix-game/research/tunshi-fc'
d = open(ROM, 'rb').read()


def f(page, cpu):
    """8KB 页 page 映射 CPU $8000-$9FFF -> 文件偏移"""
    return page * 0x2000 + (cpu - 0x8000) + 0x10


# ---- 字形身份（优先级同 pg36_37_records.py）----
ident = {}
for r in csv.DictReader(io.open(ROOT + '/数据表/角色/glyph-table.csv', encoding='utf-8-sig')):
    g = int(r['glyph_id_dec'])
    ident[g] = r['hanzi_worker'] or r['hanzi_myread'] or r['hanzi_old_fontmap'] or ''


def dec(bs):
    out = []
    for b in bs:
        if b in (0x00, 0xFF, 0xFE):
            out.append('·')
        else:
            h = ident.get(b, '')
            out.append(h if h else '<g%02X>' % b)
    return ''.join(out)


print('=== A. 兵法表（bank 0x17=十进制23 口径，$9BA2 起）===')
off1 = f(0x17, 0x9BA2)
off2 = f(0x17, 0x9D32)
print('区间1 $9BA2=$9D32: file 0x%X-0x%X = %d B' % (off1, off2, off2 - off1))
# 周期性探测：找使 [i]==[i+stride] 对齐率最高的 stride（8..24）
region = d[off1:off2]
for stride in range(8, 25):
    if len(region) <= stride:
        continue
    same = sum(1 for i in range(len(region) - stride) if region[i] == region[i + stride])
    print('  stride %2d: 自对齐 %.1f%%' % (stride, 100.0 * same / (len(region) - stride)))
# 20B 假设下逐条 dump
print('-- 按 20B/条 dump 前 5 条 + 末 2 条 --')
for i in list(range(5)) + [18, 19]:
    b = d[off1 + i * 20: off1 + (i + 1) * 20]
    print('  rec%-2d %s | name8=%s | rest=%s' % (i, b.hex(' '), b[1:9].hex(' '), b[9:].hex(' ')))
    print('        name8 解码: %s' % dec(b[1:9]))

print()
print('=== A2. 兵法表区间2 $9D32 起 0x140B（40 条假设）===')
r2 = d[off2:off2 + 0x140]
print('  hex 前 64B:', r2[:64].hex(' '))
for stride in (10, 16, 20):
    if len(r2) > stride:
        same = sum(1 for i in range(len(r2) - stride) if r2[i] == r2[i + stride])
        print('  stride %2d 自对齐 %.1f%%' % (stride, 100.0 * same / (len(r2) - stride)))

print()
print('=== B. 名将列传 bank31 页38 PRG 0x68E40 ===')
base = 0x68E40
seg = d[base:base + 256 * 14]
print('  前 3 条:')
for i in range(3):
    print('   rec%-3d %s -> %s' % (i, seg[i * 14:(i + 1) * 14].hex(' '), dec(seg[i * 14:(i + 1) * 14])))
empties = [i for i in range(256) if not seg[i * 14:(i + 1) * 14].strip(b'\x00')]
print('  全零记录:', empties[:10], '共', len(empties))

print()
print('=== C. BanG1NIN& 传说串全 PRG 搜索 ===')
pat = bytes.fromhex('41E64542616E49314E494E26')
i = d.find(pat)
print('  命中:', 'file 0x%X' % i if i >= 0 else '未命中')
# 放宽：BanG1NIN 的 ASCII 段
pat2 = b'BanG1NIN'
j = d.find(pat2)
print('  ASCII "BanG1NIN":', 'file 0x%X' % j if j >= 0 else '未命中')
if j >= 0:
    print('  上下文 32B:', d[j - 8:j + 24].hex(' '))

print()
print('=== D. characters.csv 四段默认数据标签错位复核 ===')
rows = {r['cpu_addr']: r for r in csv.DictReader(io.open(ROOT + '/数据表/数值/characters.csv', encoding='utf-8-sig'))} if True else {}
hdr_ok = 'cpu_addr' in (list(rows.values())[0].keys() if rows else [])
print('  characters.csv 行数:', len(rows), '列含 cpu_addr:', hdr_ok)
pairs = [('9CA5', 7), ('9CAC', 18), ('9CBE', 30), ('9CDC', 30)]
for cpu, n in pairs:
    rom_b = d[f(0x22, int(cpu, 16)):f(0x22, int(cpu, 16)) + n]
    csv_h = rows.get('$' + cpu, {}).get('record_hex', '').replace(' ', '').lower()
    rom_h = rom_b.hex()
    print('  $%s ROM=%s | CSV=%s | %s' % (cpu, rom_h[:40], csv_h[:40], 'MATCH' if csv_h == rom_h else 'MISMATCH'))