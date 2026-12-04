#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_hunt.py — 地图数据静态定位（只读，P2 静态侧）

策略：
  A) 全 bank 贪心线性反汇编（视 bank 映射到 CPU $8000-$BFFF），
     收集所有 $2000-$2007(PPU) / $4014(OAM) / $4016-$4017(输入) / $8000-$8001(bank) 操作，
     按 bank 聚合并定位所在例程（向前找最近的 JSR 目标 或 RTS 后首指令边界）。
  B) 对含 $2007 写的例程，打印完整例程代码。
  C) 扫描 (w,h) 候选地图头。
用法: python map_hunt.py A [BANKS]      # 例 A ; A 14 21 28
      python map_hunt.py C
      python map_hunt.py D            # 例程全文（B 的输出 key）
"""
import sys, os, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
NB = len(prg) // 0x4000
BASE0 = 0x8000

def sweep(b):
    """贪心线性反汇编 bank b (CPU $8000 基) -> [(off, cpu, d)]"""
    base = b * 0x4000
    out = []
    p = 0
    while p < 0x4000:
        d = R.decode(prg, base + p, BASE0 + p)
        if d is None:
            p += 1
            continue
        out.append((base + p, BASE0 + p, d))
        p += d['length']
    return out

def routine_bounds(ins):
    """给定 [(off,cpu,d)]，返回 {off: routine_start}：边界 = JSR 目标 与 RTS/RTI 后首指令"""
    starts = set()
    for o, c, d in ins:
        if d['mnemonic'] in ('JSR',) and d['target'] is not None and BASE0 <= d['target'] < BASE0 + 0x4000:
            starts.add(base_of(d['target']))
    return starts

_bank_base = {}
def base_of(cpu_or_off_val):
    raise RuntimeError

def analyze(bank_list):
    res = {}
    for b in bank_list:
        ins = sweep(b)
        base = b * 0x4000
        # 例程起点：JSR 目标 + RTS/RTI 后一字节
        starts = set()
        for i, (o, c, d) in enumerate(ins):
            if d['mnemonic'] == 'JSR' and d['target'] is not None and BASE0 <= d['target'] < BASE0 + 0x4000:
                starts.add(d['target'])
            if d['mnemonic'] in ('RTS', 'RTI') and i + 1 < len(ins):
                starts.add(ins[i + 1][1])
        starts = sorted(starts)
        # PPU/IO 命中
        hits = []
        for o, c, d in ins:
            t = d['target']
            if t is None:
                continue
            if 0x2000 <= t <= 0x2007 or t in (0x4014, 0x4016, 0x4017):
                hits.append((c, d))
        # 归属例程
        import bisect
        groups = collections.defaultdict(list)
        for c, d in hits:
            i = bisect.bisect_right(starts, c) - 1
            st = starts[i] if i >= 0 else -1
            groups[st].append((c, d))
        res[b] = (ins, starts, groups)
        print('=== bank%02d: 线性 %d 指令, 例程起点 %d 个, PPU/IO 命中 %d 个 ===' % (
            b, len(ins), len(starts), len(hits)))
        for st, items in sorted(groups.items(), key=lambda kv: -len(kv[1])):
            if len(items) < 2:
                continue
            print('  routine $%04X (file 0x%05X): %s' % (
                st, 0x10 + base + (st - BASE0) if st >= 0 else 0,
                ' '.join('%s@%04X' % (R.fmt_insn(d), c) for c, d in items[:14])))
        print()
    return res

def dump_routine(b, start, res=None):
    ins, starts, groups = res[b] if res else analyze([b])
    import bisect
    i = bisect.bisect_right(starts, start)
    end = starts[i] if i < len(starts) else starts[-1] + 0x4000
    print('--- bank%02d routine $%04X .. (file 0x%05X) ---' % (b, start, 0x10 + b * 0x4000 + start - BASE0))
    for c, d in [x for x in ins if start <= x[1] < end]:
        print('  C:%04X file:0x%05X %-11s %-10s' % (c, 0x10 + b * 0x4000 + c - BASE0,
              R.fmt_insn(d), d['mode']))
    print()

def head_scan():
    """(w,h) 候选地图头：w,h 合理；后续第3字节(tileset)小；tile 区字节值域小；
       或者 header 后跟 u16 指针。输出候选供人工判读。"""
    out = []
    for b in range(NB):
        base = b * 0x4000
        for o in range(0, 0x4000 - 8):
            w = prg[base + o]
            h = prg[base + o + 1]
            if not (4 <= w <= 64 and 2 <= h <= 64):
                continue
            wh = w * h
            # 判据1：tileset 字节 < 32 且 tile 区字节 < 0x100 且 distinct 小
            ts = prg[base + o + 2]
            if ts > 0x40:
                continue
            arr = prg[base + o + 3: base + o + 3 + wh]
            if len(arr) < wh:
                continue
            distinct = len(set(arr))
            mx = max(arr) if arr else 0
            small = sum(1 for x in arr if x < 0x40)
            if distinct >= 40 or mx > 0xF0:
                continue
            if small / len(arr) < 0.85:
                continue
            out.append((b, o, w, h, ts, distinct, mx))
    print('=== (w,h) 候选地图头 ===')
    print('bank file_off   w  h area tileset distinct max')
    for b, o, w, h, ts, dist, mx in out:
        print('  %02d  0x%05X  %3d %3d %5d   %3d      %3d %3d' % (
            b, 0x10 + b * 0x4000 + o, w, h, w * h, ts, dist, mx))
    print('total %d' % len(out))

if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'A'
    if cmd == 'A':
        banks = [int(x) for x in sys.argv[2:]] or list(range(NB))
        analyze(banks)
    elif cmd == 'D':
        b = int(sys.argv[2], 0); start = int(sys.argv[3], 0)
        res = analyze([b])
        dump_routine(b, start, res)
    elif cmd == 'D2':
        # 直接按 [start, end) 区间打印 bank b 的指令（线性态）
        b = int(sys.argv[2], 0); lo = int(sys.argv[3], 0); hi = int(sys.argv[4], 0)
        for o, c, d in sweep(b):
            if lo <= c <= hi:
                print('  C:%04X file:0x%05X %-11s %-10s' % (c, 0x10 + b * 0x4000 + c - BASE0,
                      R.fmt_insn(d), d['mode']))