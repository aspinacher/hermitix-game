#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_analyze.py — 从 title_font_prg_reads.csv / chr_uploads.csv 提取上传块拓扑
(只读 ROM; 只写本目录 CSV/txt)
"""
import os, sys, csv, collections

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
import romtool as R                                        # noqa: E402

raw = open(ROM, 'rb').read()
prg = raw[0x10:]

# ---- 读 CHR 写(带源) ----
rows = []
with open(os.path.join(HERE, 'title_font_chr_uploads.csv'), encoding='utf-8') as fo:
    for r in csv.DictReader(fo):
        rows.append(r)
print('[load] chr_upload rows=%d' % len(rows))

# ---- 读 PRG 读日志(窗口) ----
allreads = []
with open(os.path.join(HERE, 'title_font_prg_reads.csv'), encoding='utf-8') as fo:
    for r in csv.DictReader(fo):
        r['frame'] = int(r['frame'])
        r['pc'] = int(r['inst_pc'], 16)
        r['addr'] = int(r['read_addr'], 16)
        r['val'] = int(r['read_val'], 16)
        r['r6'] = int(r['r6']); r['r7'] = int(r['r7'])
        r['foff'] = int(r['file_off'], 16)
        allreads.append(r)
print('[load] prg_reads rows=%d' % len(allreads))

# =====================================================================
#  1) 上传块: 连续 CHR 写 + 连续源
# =====================================================================
evs = []
for r in rows:
    evs.append({'f': int(r['frame']), 'pc': int(r['inst_pc'], 16),
                'ppu': int(r['ppu_addr'], 16),
                'srcfoff': int(r['src_file_off'], 16) if r['src_file_off'] else None,
                'srcpc': int(r['src_pc'], 16) if r['src_pc'] else None,
                'srca': int(r['src_addr'], 16) if r['src_addr'] else None,
                'r7': int(r['src_r7']) if r['src_r7'] else None,
                'r6': int(r['src_r6']) if r['src_r6'] else None})
evs.sort(key=lambda e: (e['f'], e['ppu']))

blocks = []
cur = None
for e in evs:
    if cur is None or e['f'] != cur['f'] or e['ppu'] != cur['ppu_end'] + 1 \
            or e['srcfoff'] != (cur['srcfoff_end'] + 1 if cur['srcfoff_end'] is not None else None):
        cur = {'f': e['f'], 'ppu': e['ppu'], 'ppu_end': e['ppu'],
               'srcfoff': e['srcfoff'], 'srcfoff_end': e['srcfoff'], 'n': 0,
               'pcs': collections.Counter(), 'srcpcs': collections.Counter(),
               'r7s': collections.Counter(), 'srca': e['srca']}
        blocks.append(cur)
    cur['ppu_end'] = e['ppu']
    cur['srcfoff_end'] = e['srcfoff']
    cur['n'] += 1
    cur['pcs'][e['pc']] += 1
    if e['srcpc'] is not None:
        cur['srcpcs'][e['srcpc']] += 1
        cur['r7s'][e['r7']] += 1

print('\n===== 上传块(连续 ppu + 连续源文件偏移) =====')
print('块数=%d' % len(blocks))
for b in blocks:
    print(' 帧%-3d ppu %04X-%04X  n=%-5d  src f=%s  writerPC=%s readerPC=%s r7=%s srca=%04X' % (
        b['f'], b['ppu'], b['ppu_end'], b['n'],
        ('%05X-%05X' % (b['srcfoff'], b['srcfoff_end'])) if b['srcfoff'] else 'NONE(const fill)',
        dict(b['pcs']), dict(b['srcpcs']), dict(b['r7s']), b['srca'] or 0))

# =====================================================================
#  2) 帧5-13 各 (readerPC, r6, r7) 的源文件偏移包络
# =====================================================================
print('\n===== 帧5-13 源包络(按 readerPC/r6/r7) =====')
agg = collections.defaultdict(list)
for r in allreads:
    if 5 <= r['frame'] <= 13:
        agg[(r['frame'], r['pc'], r['r6'], r['r7'])].append(r['foff'])
for k in sorted(agg):
    v = agg[k]
    print(' 帧%-3d pc=%04X r6=%-3d r7=%-3d n=%-6d foff=%05X-%05X' % (
        k[0], k[1], k[2], k[3], len(v), min(v), max(v)))

# =====================================================================
#  3) $BE00-$BFFF 上传的 512B vs 已知记录
# =====================================================================
KNOWN = {
    '请': [0x3FA10, 0x83370], '输': [0x3FA30, 0x96650], '入': [0x3FAF0, 0x84390],
    '你': [0x3FB10, 0x88510], '的': [0x3FB30, 0x82930], '记': [0x3FB50, 0x84350],
    '录': [0x3FB70, 0x84730], '码': [0x3FB90],
}
print("\n===== 3) $BE00-$BFFF (r7=27) 上传数据 512B 结构 =====")
blob = prg[0x37E00:0x37E00 + 512]
for i in range(0, 512, 32):
    blk = blob[i:i + 32]
    tiles = [blk[j:j + 8] for j in range(0, 32, 8)]
    nz = [t for t in tiles if any(t)]
    print('  +%03X f=%05X: TL=%s BL=%s TR=%s BR=%s  非空瓦片数=%d' % (
        i, 0x37E00 + i + 0x10,
        tiles[0].hex(' '), tiles[1].hex(' '), tiles[2].hex(' '), tiles[3].hex(' '),
        len(nz)))
    if i >= 128:
        break

print('\n  --- 与已知 8 字记录逐字节比对 ---')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        for i in range(0, 512, 32):
            if blob[i:i + 32] == ref:
                print('  命中: 0x37E00+%03X == %s @ %05X' % (i, name, o))
        # 也逐瓦片比
        for j in range(0, 32, 8):
            if ref[j:j + 8] and any(ref[j:j + 8]):
                for i in range(0, 512, 8):
                    if blob[i:i + 8] == ref[j:j + 8]:
                        print('    瓦片命中: 0x37E00+%03X == %s@%05X tile+%02X' % (i, name, o, j))
                        break

print('\n  --- 0x37E00 区域 512B 的非零 8B 瓦片清单 ---')
for i in range(0, 512, 8):
    if any(blob[i:i + 8]):
        print('   f=%05X  %s' % (0x37E00 + i + 0x10, blob[i:i + 8].hex(' ')))

# =====================================================================
#  4) 组1/组2 记录在整 ROM 的副本统计
# =====================================================================
print('\n===== 4) 组1/组2 32B 记录全 PRG 副本搜索 =====')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        if not any(ref):
            print('  %s @%05X 全零(跳过)' % (name, o))
            continue
        hits = []
        start = 0
        while True:
            p = prg.find(ref, start)
            if p < 0:
                break
            hits.append(p + 0x10)
            start = p + 1
        print('  %s @%05X 副本 %d 处: %s' % (name, o, len(hits),
                                            ' '.join('%05X' % h for h in hits[:12])))