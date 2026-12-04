#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""sram5_source.py — 追溯 $5000-$5FFF 内 1024B RAM 代码块的 ROM 源, 并反汇编 $5300-$5360。

上一轮 sram5_routine.py 实证:
  - boot 期 PC $EEF1 向 $5100-$54FF 写入 1024 字节(即把一段 ROM 代码搬进 $5xxx RAM)
  - 记录码界面帧 128-130 取指 PC = $533E / $5347, 读取 prg 0x84320 起 64B
  - 固定 bank 也有等价例程 $C63A/$C63E
本脚本回答:
  1. $5100-$54FF 这 1024B 在 ROM 里的源偏移(精确匹配检索)
  2. $5300-$5360 的逐指令反汇编(用 romtool.decode, buffer = sram5 自身)
  3. 谁 JSR/JMP 到 $533E/$5341(在 sram5 与固定 bank 中检索 20 3E 53 / 20 41 53 / 4C 3E 53)
"""
import os, sys, collections

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
from nesemu import NES           # noqa: E402
from play import parse_script     # noqa: E402
import romtool                    # noqa: E402

FRAMES = 135
SCRIPT = '60:8:5,120:8:5'
raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)
    print(s)


nes = NES(raw, fixed_mode='A', trace=False)
ST = {'frame': 0, 'pc': 0, 'in_fetch': False}
_read, _fetch = nes.read, nes.fetch


def ft():
    ST['in_fetch'] = True
    try:
        return _fetch()
    finally:
        ST['in_fetch'] = False


nes.fetch = ft
nes.btn_script = parse_script(SCRIPT)
nes.run_frames(FRAMES, on_frame=lambda n: ST.__setitem__('frame', n.frame))

sr5 = bytes(nes.sram5)

P('=== RAM 代码块 $5100-$54FF 的 ROM 源检索 ===')
blk = sr5[0x100:0x500]
P('块长 %d 字节, 头 16B: %s' % (len(blk), ' '.join('%02X' % b for b in blk[:16])))
hits = []
i = prg.find(blk)
while i >= 0 and len(hits) < 16:
    hits.append(i)
    i = prg.find(blk, i + 1)
if hits:
    P('PRG 精确副本 (prg 偏移 -> 文件偏移 = +0x10):')
    for h in hits:
        P('  prg 0x%X  file 0x%X  (bank %d / page %d)' % (h, h + 0x10, h // 0x4000, h // 0x2000))
else:
    P('PRG 无 1024B 整块精确副本; 改用 32B 子块检索')
    for k in range(0, 0x400, 0x20):
        sub = sr5[0x100 + k:0x100 + k + 0x20]
        j = prg.find(sub)
        if j >= 0:
            P('  $%04X <- prg 0x%X file 0x%X' % (0x5100 + k, j, j + 0x10))

P()
P('=== $5300-$5360 反汇编 (buffer = sram5, cpu base $5000) ===')
buf = b'\x00' * 0x500 + sr5 + b'\x00' * 0x100
pc = 0x5300
off = 0x300 + (pc - 0x5000)
while pc < 0x5370:
    d = romtool.decode(buf, off, pc)
    if d is None:
        P('$%04X: <.byte $%02X>' % (pc, buf[off]))
        pc += 1; off += 1
        continue
    P('$%04X: %s' % (pc, romtool.fmt_insn(d)))
    pc += d['n']; off += d['n']

P()
P('=== 谁引用 $533F / $5341 / $533E ===')
for tgt in (0x533E, 0x533F, 0x5341, 0x5347):
    pats = []
    for pre, nm in ((b'\x20', 'JSR'), (b'\x4c', 'JMP')):
        p = pre + bytes([tgt & 0xFF, tgt >> 8])
        pats.append((p, nm))
    found = []
    for p, nm in pats:
        i = sr5.find(p)
        while i >= 0 and len(found) < 6:
            found.append((nm, 0x5000 + i))
            i = sr5.find(p, i + 1)
    P('$%04X: %s' % (tgt, ' '.join('%s@$%04X' % (nm, a) for nm, a in found) or '(sram5 内无直接引用)'))

P()
P('=== 固定 bank / 全 PRG 中 JSR $C63A (20 3A C6) 的调用点 ===')
pat = b'\x20\x3a\xc6'
i = prg.find(pat); n = 0
while i >= 0 and n < 20:
    P('  prg 0x%X file 0x%X' % (i, i + 0x10))
    n += 1
    i = prg.find(pat, i + 1)
P('  合计(前20): %d' % n)

P()
P('=== sram5 $52E0-$5300 (调用方上下文) ===')
for o in range(0x2E0, 0x300, 16):
    P('$%04X: %s' % (0x5000 + o, ' '.join('%02X' % b for b in sr5[o:o + 16])))

open(os.path.join(HERE, 'sram5_source.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
P()
P('[written] 调查档案/临时/sram5_source.txt')