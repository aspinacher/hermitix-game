#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""title_font_trace.py — 帧1-20 标题字形上传例程 PRG 读序列实时取证（只读 ROM / 只新建文件）

目标(对应主理人任务书):
  T1  逐 PC 记录帧 1-20 内 $C643 上传标题瓦片时的 PRG 读序列:
      取指 PC、读地址、读值、r6/r7 状态、PRG/文件偏移、指令反汇编
  T2  判定 CPU $BE00 是指针表(16位小端数组)还是线性数据
  T3  附带: 记录码界面 NT 瓦片 0x01-0x09 (数字 0-9) 的字形记录位图文件偏移

实现: 包装(monkeypatch) NES 实例的方法 read/fetch/ppu_write/step。
      严禁修改磁盘上的 nesemu.py / play.py。

用法: python title_font_trace.py [--frames 20]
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
import romtool as R                        # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument('--frames', type=int, default=20)
ap.add_argument('--fixed', default='A', choices=['A', 'B'])
args = ap.parse_args()

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
PRG_LEN = len(prg)
N16 = PRG_LEN // 0x4000
FIXED_BASE = (N16 - 1) * 0x4000            # bank39 在 prg 内的偏移
assert raw[0:4] == b'NES\x1a'

_dcache = {}


def disasm_at(pc, poff):
    """poff: prg 内偏移 -> 'AD 07 200  LDA $2007'"""
    k = (pc, poff)
    if k not in _dcache:
        d = R.decode(prg, poff, pc)
        if d is None:
            _dcache[k] = '.byte $%02X' % prg[poff]
        else:
            bs = ' '.join('%02X' % x for x in d['bytes'])
            _dcache[k] = '%-8s %s' % (bs, R.fmt_insn(d))
    return _dcache[k]


# =====================================================================
#  构造 NES 实例并包装(monkeypatch) read / fetch / ppu_write / step
# =====================================================================
nes = NES(raw, fixed_mode=args.fixed, trace=False)   # 关内置追踪, 全部自管

state = {'frame': 0, 'inst_pc': 0, 'inst_off': 0, 'in_fetch': False}

_read = nes.read
_fetch = nes.fetch
_ppu_write = nes.ppu_write
_step = nes.step

PRG_READS = []      # 每条形数据读
CHR_WRITES = []     # CHR-RAM 写 + 其源读
NT_WRITES = []     # NT 写
_since_chr = []     # 自上次 CHR 写以来的 PRG 读(环形, 最多 64)


def region_of(a):
    return 'FIX' if a >= 0xC000 else ('R7' if a >= 0xA000 else 'R6')


def _wrapped_fetch():
    state['in_fetch'] = True
    is_first = (nes.pc == state['inst_pc'])
    try:
        v = _fetch()
    finally:
        state['in_fetch'] = False
    if is_first:
        try:
            state['inst_off'] = nes.prg_off(state['inst_pc'])
        except Exception:
            state['inst_off'] = 0
    return v


def _wrapped_read(addr):
    a = addr & 0xFFFF
    v = _read(a)
    if a >= 0x8000 and not state['in_fetch']:
        r6, r7 = nes.r[6], nes.r[7]
        poff = nes.prg_off(a)
        rec = {'frame': state['frame'], 'pc': state['inst_pc'],
               'inst_off': state['inst_off'], 'addr': a, 'val': v,
               'r6': r6, 'r7': r7, 'poff': poff, 'foff': poff + 0x10,
               'region': region_of(a), 'follow': []}
        PRG_READS.append(rec)
        _since_chr.append(rec)
        if len(_since_chr) > 64:
            del _since_chr[:-64]
    return v


def _wrapped_ppu_write(addr, val):
    r = addr & 7
    if r == 7 and state['frame'] >= 1:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            CHR_WRITES.append({'frame': state['frame'], 'pc': state['inst_pc'],
                               'ppu': a, 'val': val & 0xFF,
                               'srcs': list(_since_chr[-8:])})
            del _since_chr[:]
        elif a < 0x3F00:
            NT_WRITES.append({'frame': state['frame'], 'pc': state['inst_pc'],
                              'ppu': 0x2000 + nes.nt_index(a), 'val': val & 0xFF})
    return _ppu_write(addr, val)


def _wrapped_step():
    state['inst_pc'] = nes.pc
    return _step()


nes.read = _wrapped_read
nes.fetch = _wrapped_fetch
nes.ppu_write = _wrapped_ppu_write
nes.step = _wrapped_step


def on_frame(n):
    state['frame'] = n.frame


# =====================================================================
#  运行
# =====================================================================
nes.btn_script = []
ok = nes.run_frames(args.frames, on_frame=on_frame)
print('[run] frames=%d halted=%s reason=%s' % (args.frames, nes.halt, nes.halt_reason or '-'))
print('[run] PRG_READS=%d CHR_WRITES=%d NT_WRITES=%d' %
      (len(PRG_READS), len(CHR_WRITES), len(NT_WRITES)))

# =====================================================================
#  CSV 落盘
# =====================================================================
p_reads = os.path.join(HERE, 'title_font_prg_reads.csv')
with open(p_reads, 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'inst_pc', 'inst_disasm', 'read_addr', 'read_val',
                'r6', 'r7', 'region', 'prg_off', 'file_off'])
    for r in PRG_READS:
        w.writerow([r['frame'], '%04X' % r['pc'],
                    disasm_at(r['pc'], r['inst_off']),
                    '%04X' % r['addr'], '%02X' % r['val'], r['r6'], r['r7'],
                    r['region'], '%05X' % r['poff'], '%05X' % r['foff']])

# 窗口读 + 其后续 PRG 读(指针表判定用): 事后重放
followmap = collections.defaultdict(list)
idx_by_pc = collections.defaultdict(list)
for i, r in enumerate(PRG_READS):
    idx_by_pc[(r['frame'], r['pc'])].append(i)
for i, r in enumerate(PRG_READS):
    if 0xBE00 <= r['addr'] <= 0xBFFF:
        j = i + 1
        while j < len(PRG_READS) and len(r['follow']) < 6:
            n = PRG_READS[j]
            if n['frame'] != r['frame']:
                break
            if n['pc'] != r['pc'] and len(r['follow']) >= 3:
                break
            r['follow'].append(n)
            j += 1

p_win = os.path.join(HERE, 'title_font_be00_window.csv')
with open(p_win, 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'inst_pc', 'inst_disasm', 'read_addr', 'read_val', 'r6', 'r7',
                'file_off', 'follow_idx', 'follow_pc', 'follow_disasm', 'follow_addr',
                'follow_val', 'follow_file_off'])
    for r in PRG_READS:
        if not (0xBE00 <= r['addr'] <= 0xBFFF):
            continue
        if not r['follow']:
            w.writerow([r['frame'], '%04X' % r['pc'], disasm_at(r['pc'], r['inst_off']),
                        '%04X' % r['addr'], '%02X' % r['val'], r['r6'], r['r7'],
                        '%05X' % r['foff'], '', '', '', '', '', ''])
        for k, x in enumerate(r['follow']):
            w.writerow([r['frame'], '%04X' % r['pc'], disasm_at(r['pc'], r['inst_off']),
                        '%04X' % r['addr'], '%02X' % r['val'], r['r6'], r['r7'],
                        '%05X' % r['foff'], k, '%04X' % x['pc'],
                        disasm_at(x['pc'], x['inst_off']), '%04X' % x['addr'],
                        '%02X' % x['val'], '%05X' % x['foff']])

p_chr = os.path.join(HERE, 'title_font_chr_uploads.csv')
with open(p_chr, 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'inst_pc', 'inst_disasm', 'ppu_addr', 'val',
                'src_pc', 'src_disasm', 'src_addr', 'src_val', 'src_r6', 'src_r7',
                'src_file_off'])
    for c in CHR_WRITES:
        for s in c['srcs']:
            w.writerow([c['frame'], '%04X' % c['pc'], disasm_at(c['pc'], c.get('inst_off', 0)),
                        '%04X' % c['ppu'], '%02X' % c['val'],
                        '%04X' % s['pc'], disasm_at(s['pc'], s['inst_off']),
                        '%04X' % s['addr'], '%02X' % s['val'],
                        s['r6'], s['r7'], '%05X' % s['foff']])

p_nt = os.path.join(HERE, 'title_font_nt_writes.csv')
with open(p_nt, 'w', newline='', encoding='utf-8') as fo:
    w = csv.writer(fo)
    w.writerow(['frame', 'inst_pc', 'nt_addr', 'val'])
    for c in NT_WRITES:
        w.writerow([c['frame'], '%04X' % c['pc'], '%04X' % c['ppu'], '%02X' % c['val']])

print('[csv] ' + p_reads)
print('[csv] ' + p_win)
print('[csv] ' + p_chr)
print('[csv] ' + p_nt)

# =====================================================================
#  分析 A: CHR 写按 PC / 帧聚合
# =====================================================================
print('\n===== A. CHR-RAM 写聚合 (帧1-20) =====')
bypc = collections.Counter((c['frame'], c['pc']) for c in CHR_WRITES)
for (fr, pc), n in sorted(bypc.items())[:40]:
    off = (FIXED_BASE + (pc - 0xC000) + 0x10) if pc >= 0xC000 else None
    print('  frame=%-3d pc=%04X%s  chr_writes=%d' % (fr, pc, (' file:0x%05X' % off) if off else '', n))

print('\n===== A2. CHR 写的源 PRG 读形态(去重) =====')
seen = set()
for c in CHR_WRITES:
    key = (c['pc'], tuple((s['pc'], s['addr']) for s in c['srcs']))
    if key in seen:
        continue
    seen.add(key)
    src = '; '.join('pc=%04X LD %04X=%02X f=%05X(r6=%d,r7=%d)' % (
        s['pc'], s['addr'], s['val'], s['foff'], s['r6'], s['r7']) for s in c['srcs'][:3])
    print('  f%-3d pc=%04X ppu=%04X<=%02X  src: %s' % (c['frame'], c['pc'], c['ppu'], c['val'], src))
    if len(seen) > 40:
        break

# =====================================================================
#  分析 B: $BE00-$BFFF 窗口读序列
# =====================================================================
print('\n===== B. $BE00-$BFFF 窗口 PRG 读序列 =====')
win = [r for r in PRG_READS if 0xBE00 <= r['addr'] <= 0xBFFF]
print('  窗口读总数=%d' % len(win))
byfr = collections.OrderedDict()
for r in win:
    byfr.setdefault(r['frame'], []).append(r)
for fr, rs in list(byfr.items())[:12]:
    pcs = collections.Counter(r['pc'] for r in rs)
    r67 = collections.Counter((r['r6'], r['r7']) for r in rs)
    print('  frame=%-3d reads=%-5d pcs=%s  (r6,r7)=%s' % (fr, len(rs), dict(pcs), dict(r67)))
    print('    前16读: ' + ' '.join('%04X:%02X' % (r['addr'], r['val']) for r in rs[:16]))

print('\n===== B2. 窗口读地址序列(帧9-13, 前150条) =====')
seq = [r for r in win if 9 <= r['frame'] <= 13]
print('  ' + ' '.join('%04X' % r['addr'] for r in seq[:150]))
steps = collections.Counter()
for a, b in zip(seq, seq[1:]):
    if a['pc'] == b['pc'] and a['frame'] == b['frame']:
        steps[(b['addr'] - a['addr']) & 0xFFFF] += 1
print('  同 PC 相邻读步长分布: %s' % dict(steps))
# 各 pc 的读次数
print('  各 PC 读次数: %s' % dict(collections.Counter(r['pc'] for r in seq)))
print('  各 (r6,r7): %s' % dict(collections.Counter((r['r6'], r['r7']) for r in seq)))

# =====================================================================
#  分析 C: 指针表假说
# =====================================================================
print('\n===== C. $BE00 指针表假说检验 =====')
for r7v in (27, 53):
    base = r7v * 0x2000 + (0xBE00 - 0xA000)
    bs = prg[base:base + 64]
    print('  r7=%d -> $BE00 = file 0x%05X : %s' % (r7v, base + 0x10, bs.hex(' ')))
    ptrs = [(bs[i + 1] << 8) | bs[i] for i in range(0, 64, 2)]
    print('     LE16 前16项: %s' % ' '.join('%04X' % p for p in ptrs[:16]))
    r6v = r7v - 1
    outs = []
    for p in ptrs[:8]:
        if 0x8000 <= p < 0xA000:
            outs.append('%05X' % (r6v * 0x2000 + (p - 0x8000) + 0x10))
        elif 0xA000 <= p < 0xC000:
            outs.append('%05X' % (r7v * 0x2000 + (p - 0xA000) + 0x10))
        else:
            outs.append('FIX:%04X' % p)
    print('     解到文件偏移(r6=%d,r7=%d): %s' % (r6v, r7v, ' '.join(outs)))

# =====================================================================
#  分析 D: 已知 8 个标题字 32B 记录 vs 实际上传序列
# =====================================================================
KNOWN = {
    '请': [0x3FA10, 0x83370], '输': [0x3FA30, 0x96650], '入': [0x3FAF0, 0x84390],
    '你': [0x3FB10, 0x88510], '的': [0x3FB30, 0x82930], '记': [0x3FB50, 0x84350],
    '录': [0x3FB70, 0x84730], '码': [0x3FB90],
}
print('\n===== D. 已知标题字记录文件偏移 =====')
for k, v in KNOWN.items():
    print('  %s: %s' % (k, ' '.join('%05X' % x for x in v)))

# 上传流中 $BE00-$BFFF 窗口内连续读的 32B 块
print('\n===== D2. 窗口内连续读分块(>=8B) =====')
blocks = []
cur = []
for r in win:
    if cur and (r['addr'] != (cur[-1]['addr'] + 1) or r['frame'] != cur[-1]['frame']
                or r['r7'] != cur[-1]['r7']):
        if len(cur) >= 8:
            blocks.append(cur)
        cur = []
    cur.append(r)
if len(cur) >= 8:
    blocks.append(cur)
print('  块数=%d' % len(blocks))
for b in blocks[:24]:
    f = b[0]['foff'] - 0x10
    n = len(b)
    print('  帧%-3d pc=%04X %04X-%04X len=%-3d file=%05X-%05X (r7=%d) 32B? %s' % (
        b[0]['frame'], b[0]['pc'], b[0]['addr'], b[-1]['addr'], n, f,
        f + n - 1, b[0]['r7'], 'YES' if n % 32 == 0 else 'no'))
    if n == 32:
        blob = prg[f:f + 32]
        for k, offs in KNOWN.items():
            for o in offs:
                if blob == prg[o:o + 32]:
                    print('        >>> 32B 记录 == %s @ %05X' % (k, o))

# =====================================================================
#  分析 E: 非窗口读的源文件偏移分布(上传流真实数据源)
# =====================================================================
print('\n===== E. 上传窗口期(帧9-13) 全部 PRG 读的文件偏移区间 =====')
sub = [r for r in PRG_READS if 9 <= r['frame'] <= 13]
print('  读总数=%d' % len(sub))
byreg = collections.Counter(r['region'] for r in sub)
print('  区域分布: %s' % dict(byreg))
print('  (r6,r7) 分布: %s' % dict(collections.Counter((r['r6'], r['r7']) for r in sub)))
# 按帧列文件偏移 min/max
for fr in range(9, 14):
    rs = [r for r in sub if r['frame'] == fr]
    if not rs:
        continue
    print('  帧%-3d n=%-5d foff_min=%05X foff_max=%05X' % (
        fr, len(rs), min(r['foff'] for r in rs), max(r['foff'] for r in rs)))

print('\n[ done ]')