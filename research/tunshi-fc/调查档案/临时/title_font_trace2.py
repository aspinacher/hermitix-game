#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_trace2.py — 修正版: CHR 写→源读严格归因 + 完整 tile←源 表 + 长跑检测组1/组2
(只读 ROM; 只新建文件到本目录)

修正点(v1 的问题):
  1) v1 把「常量填充写」($C655/$C658/$C667)误归因到 _since_chr 里的陈旧源读
     → v2 只取「紧前一条指令」发生的 PRG 数据读作为源
  2) v1 CSV 的 file_off = prg_off + 0x10; 本脚本两种偏移都给, 避免混淆
  3) 页寄存器 r6/r7 在写入映射时的真实语义: $8000-$9FFF<-r6, $A000-$BFFF<-r7
"""
import argparse, os, sys, csv, collections
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
from nesemu import NES                     # noqa: E402
from play import parse_script              # noqa: E402
import romtool as R                        # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=20)
ap.add_argument('--script', default='')
ap.add_argument('--fixed', default='A', choices=['A', 'B'])
args = ap.parse_args()

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
nes = NES(raw, fixed_mode=args.fixed, trace=False)

st = {'frame': 0, 'pc': 0, 'cur': [], 'last': [], 'in_fetch': False}
_read, _fetch, _ppu_write, _step = nes.read, nes.fetch, nes.ppu_write, nes.step

CHR = []      # dict(frame,pc,ppu,val,src_pc,src_addr,src_poff,src_foff,r6,r7,kind)
PREADS = []   # dict(frame,pc,addr,val,r6,r7,poff,foff)


def rd(a):
    v = _read(a)
    if a >= 0x8000 and not st['in_fetch']:
        r = {'frame': st['frame'], 'pc': st['pc'], 'addr': a, 'val': v,
             'r6': nes.r[6], 'r7': nes.r[7],
             'poff': nes.prg_off(a), 'foff': nes.prg_off(a) + 0x10}
        st['cur'].append(r)
        PREADS.append(r)
    return v


def ft():
    st['in_fetch'] = True
    try:
        return _fetch()
    finally:
        st['in_fetch'] = False


def pw(addr, val):
    r = addr & 7
    if r == 7 and st['frame'] >= 1:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            src = st['last']
            CHR.append({'frame': st['frame'], 'pc': st['pc'], 'ppu': a, 'val': val & 0xFF,
                        'src_pc': src[0]['pc'] if src else None,
                        'src_addr': src[0]['addr'] if src else None,
                        'src_poff': src[0]['poff'] if src else None,
                        'src_foff': src[0]['foff'] if src else None,
                        'r6': nes.r[6], 'r7': nes.r[7],
                        'kind': 'DATA' if src else 'FILL'})
            st['last'] = []
        elif a < 0x3F00:
            pass
    return _ppu_write(addr, val)


def sp():
    st['pc'] = nes.pc
    st['cur'] = []
    _step()
    st['last'] = st['cur']


nes.read = rd
nes.fetch = ft
nes.ppu_write = pw
nes.step = sp
nes.btn_script = parse_script(args.script)


def on_frame(n):
    st['frame'] = n.frame


nes.run_frames(args.frames, on_frame=on_frame)

print('[run] frames=%d halt=%s CHR写=%d PRG读=%d' % (args.frames, nes.halt_reason or '-',
                                                len(CHR), len(PREADS)))

# ---------- CSV: 上传流 ----------
p = os.path.join(HERE, 'title_font_upload_stream.csv')
with open(p, 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'writer_pc', 'ppu_addr', 'val', 'kind',
                'src_pc', 'src_addr', 'src_prg_off', 'src_file_off', 'r6', 'r7'])
    for c in CHR:
        w.writerow([c['frame'], '%04X' % c['pc'], '%04X' % c['ppu'], '%02X' % c['val'],
                    c['kind'],
                    '%04X' % c['src_pc'] if c['src_pc'] is not None else '',
                    '%04X' % c['src_addr'] if c['src_addr'] is not None else '',
                    '%05X' % c['src_poff'] if c['src_poff'] is not None else '',
                    '%05X' % c['src_foff'] if c['src_foff'] is not None else '',
                    c['r6'], c['r7']])
print('[csv] ' + p)

# ---------- tile ← 源 表 ----------
tile2src = {}
for c in CHR:
    t = c['ppu'] & 0x1FFF
    if c['kind'] == 'DATA':
        tile2src.setdefault((t, c['frame']), c['src_poff'])

print('\n===== tile <- 源(prg偏移) 首见表 (仅 DATA) =====')
first = {}
for c in CHR:
    if c['kind'] != 'DATA':
        continue
    t = c['ppu'] & 0x1FFF
    if t not in first:
        first[t] = (c['frame'], c['src_poff'], c['src_addr'], c['r6'], c['r7'], c['pc'])
for t in sorted(first):
    fr, off, a, r6, r7, pc = first[t]
    print('  tile %04X  f%-4d  <-prg %05X  CPU %04X (r6=%d,r7=%d)  readerPC=%04X' % (
        t, fr, off, a, r6, r7, pc))

# ---------- 源区域聚合 ----------
print('\n===== 源 prg 偏移区域聚合(按 readerPC / r6,r7) =====')
agg = collections.defaultdict(list)
for c in CHR:
    if c['kind'] != 'DATA':
        continue
    agg[(c['src_pc'], c['r6'], c['r7'])].append(c['src_poff'])
for k in sorted(agg, key=lambda x: str(x)):
    v = agg[k]
    print('  readerPC=%04X r6=%-3d r7=%-3d n=%-6d prg=%05X-%05X' % (
        k[0], k[1], k[2], len(v), min(v), max(v)))

# ---------- 组1/组2 是否曾被任何 PRG 读触及 ----------
GROUP1 = [0x3FA10, 0x3FA30, 0x3FAF0, 0x3FB10, 0x3FB30, 0x3FB50, 0x3FB70, 0x3FB90]
GROUP2 = [0x83370, 0x96650, 0x84390, 0x88510, 0x82930, 0x84350, 0x84730]
G = set(GROUP1 + GROUP2)
print('\n===== 组1/组2 32B 记录的 PRG 读触及情况(帧1-%d) =====' % args.frames)
hits = [r for r in PREADS if r['poff'] in G or (r['poff'] + 0) in G]
print('  精确触及 %d 次' % len(hits))
for r in hits[:20]:
    print('   f%-4d pc=%04X LD %04X=%02X prg=%05X' % (r['frame'], r['pc'], r['addr'], r['val'], r['poff']))
# 邻近(±32B)
near = [r for r in PREADS if any(g - 32 <= r['poff'] <= g + 64 for g in G)]
print('  邻近(±64B)触及 %d 次' % len(near))
for r in near[:20]:
    print('   f%-4d pc=%04X LD %04X=%02X prg=%05X' % (r['frame'], r['pc'], r['addr'], r['val'], r['poff']))
# 上传源里出现过吗
usrc = set(c['src_poff'] for c in CHR if c['kind'] == 'DATA')
print('  组1/组2 在上传源集合中: %s' % sorted(G & usrc))
print('  上传源 prg 范围: %05X-%05X' % (min(usrc), max(usrc)) if usrc else '  无')
print('  上传源区域: %s' % sorted(set(v // 0x2000 for v in usrc)))