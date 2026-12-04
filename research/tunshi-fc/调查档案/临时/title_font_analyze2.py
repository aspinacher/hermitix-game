#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_analyze2.py — 紧凑版上传块拓扑 + 记录比对(只读 ROM; 只写本目录 CSV/txt)"""
import os, sys, csv, collections

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
raw = open(ROM, 'rb').read()
prg = raw[0x10:]

rows = []
with open(os.path.join(HERE, 'title_font_chr_uploads.csv'), encoding='utf-8') as fo:
    for r in csv.DictReader(fo):
        rows.append(r)

allreads = []
with open(os.path.join(HERE, 'title_font_prg_reads.csv'), encoding='utf-8') as fo:
    for r in csv.DictReader(fo):
        allreads.append({'frame': int(r['frame']), 'pc': int(r['inst_pc'], 16),
                         'addr': int(r['read_addr'], 16), 'val': int(r['read_val'], 16),
                         'r6': int(r['r6']), 'r7': int(r['r7']), 'foff': int(r['file_off'], 16)})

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
               'r7s': collections.Counter(), 'srca': e['srca'], 'srcas': collections.Counter()}
        blocks.append(cur)
    cur['ppu_end'] = e['ppu']
    cur['srcfoff_end'] = e['srcfoff']
    cur['n'] += 1
    cur['pcs'][e['pc']] += 1
    if e['srcpc'] is not None:
        cur['srcpcs'][e['srcpc']] += 1
        cur['r7s'][e['r7']] += 1
        cur['srcas'][e['srca'] & 0xFF00] += 1

print('===== 上传块 compact (只列 n>=8 或 源在 0x37E00-0x38000) =====')
print('  %-4s %-10s %-5s %-14s %-22s %-16s %s' % (
    '帧', 'ppu范围', '字节', '源文件偏移', 'readerPC', '源CPU页', 'writerPC'))
for b in blocks:
    sig = b['n'] >= 8 or (b['srcfoff'] is not None and 0x37E00 <= b['srcfoff'] <= 0x38000)
    if not sig:
        continue
    src = ('%05X-%05X' % (b['srcfoff'], b['srcfoff_end'])) if b['srcfoff'] else 'const'
    print('  %-4d %04X-%04X %-5d %-14s %-22s %-16s %s' % (
        b['f'], b['ppu'], b['ppu_end'], b['n'], src,
        ','.join('%04X' % p for p in b['srcpcs']),
        ','.join('%04X' % a for a in b['srcas']),
        ','.join('%04X' % p for p in b['pcs'])))

print('\n===== 每帧 CHR 写总量 / ppu 包络 =====')
byf = collections.defaultdict(list)
for e in evs:
    byf[e['f']].append(e)
for f in sorted(byf):
    ps = [e['ppu'] for e in byf[f]]
    print('  帧%-3d n=%-5d ppu=%04X-%04X' % (f, len(ps), min(ps), max(ps)))

print('\n===== 每帧源包络(readerPC/r6/r7) =====')
agg = collections.defaultdict(list)
for r in allreads:
    agg[(r['frame'], r['pc'], r['r6'], r['r7'])].append(r['foff'])
for k in sorted(agg):
    v = agg[k]
    print('  帧%-3d pc=%04X r6=%-3d r7=%-3d n=%-6d foff=%05X-%05X' % (
        k[0], k[1], k[2], k[3], len(v), min(v), max(v)))

# ---------------------------------------------------------------
KNOWN = {
    '请': [0x3FA10, 0x83370], '输': [0x3FA30, 0x96650], '入': [0x3FAF0, 0x84390],
    '你': [0x3FB10, 0x88510], '的': [0x3FB30, 0x82930], '记': [0x3FB50, 0x84350],
    '录': [0x3FB70, 0x84730], '码': [0x3FB90],
}
print('\n===== $BE00-$BFFF(r7=27)=f 0x37E00-0x37FFF 512B: 非零瓦片清单 =====')
blob = prg[0x37E00:0x37E00 + 512]
for i in range(0, 512, 8):
    if any(blob[i:i + 8]):
        print('  f=%05X  %s' % (0x37E10 + i, blob[i:i + 8].hex(' ')))

print('\n===== 0x37E00 区域 vs 已知8字记录: 32B 整记录比对 =====')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        for i in range(0, 512, 32):
            if blob[i:i + 32] == ref:
                print('  *** 整记录命中: 0x37E00+%03X(f=%05X) == %s @ %05X' % (i, 0x37E00 + i + 0x10, name, o))
print('  (无输出=无整记录命中)')

print('\n===== 0x37E00 区域 vs 已知8字记录: 逐 8B 瓦片比对 =====')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        for j in range(0, 32, 8):
            t = ref[j:j + 8]
            if not any(t):
                continue
            for i in range(0, 512, 8):
                if blob[i:i + 8] == t:
                    print('  瓦片命中: f=%05X(+%03X) == %s@%05X tile+%02X' % (
                        0x37E10 + i, i, name, o, j))

print('\n===== 全 PRG 副本搜索(8字32B记录) =====')
for name, offs in KNOWN.items():
    for o in offs:
        ref = prg[o:o + 32]
        if not any(ref):
            print('  %s @%05X 全零跳过' % (name, o)); continue
        hits = []
        st = 0
        while True:
            p = prg.find(ref, st)
            if p < 0:
                break
            hits.append(p + 0x10); st = p + 1
        print('  %s @%05X 副本%d: %s' % (name, o, len(hits), ' '.join('%05X' % h for h in hits[:14])))

print('\n===== 0x37E00-0x38000 这512B 在全PRG的副本 =====')
ref = prg[0x37E00:0x37E00 + 512]
hits = []
st = 0
while True:
    p = prg.find(ref, st)
    if p < 0:
        break
    hits.append(p + 0x10); st = p + 1
print('  副本%d: %s' % (len(hits), ' '.join('%05X' % h for h in hits[:20])))

# 逐 32B 记录在全 PRG 的副本
print('\n===== 0x37E00 区每条32B 在全PRG副本 =====')
for i in range(0, 512, 32):
    blk = prg[0x37E00 + i:0x37E00 + i + 32]
    if not any(blk):
        continue
    hits = []
    st = 0
    while True:
        p = prg.find(blk, st)
        if p < 0:
            break
        hits.append(p + 0x10); st = p + 1
    print('  +%03X f=%05X 副本%d: %s' % (i, 0x37E00 + i + 0x10, len(hits),
                                        ' '.join('%05X' % h for h in hits[:14])))