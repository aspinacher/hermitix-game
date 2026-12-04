# -*- coding: utf-8 -*-
# U-05 step3: 原始区段 dump + $9E00/$9F00 全 bank xref + $C030-$C140 反汇编
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
prg = data[0x10:]

print('=== raw f 0x6E0D0-0x6E380 (page55 记录体头部) ===')
base = 0x6E0D0
for r in range(0, 0x2B0, 0x20):
    off = base + r
    row = data[off:off+0x20]
    # 标注 FF 位置
    marks = ' '.join(('%02X' % b) if b != 0xFF else '**' for b in row)
    print('0x%05X | %s' % (off, marks))

def dis_bank39(a, b):
    out = []
    while a < b:
        d = R.decode(prg, 39*0x4000 + (a-0xC000), a)
        if d is None:
            out.append('%04X: ??' % a); a += 1; continue
        out.append(R.fmt_insn(d)); a += d['length']
    return out

print()
print('=== bank39 $C030-$C0A0 与 $C0A0-$C140 ===')
for l in dis_bank39(0xC030, 0xC140): print(l)

# 全 PRG 找 $9E00 / $9F00 引用（opcode AD=lda abs, AE=ldx abs, BD=lda abs,X, BE=ldx abs,X）
print()
print('=== all $9E00/$9F00 refs in PRG ===')
hits = []
for off in range(0, len(prg)-2):
    op = prg[off]; a1 = prg[off+1]; a2 = prg[off+2]
    if op in (0xAD, 0xAE, 0xBD, 0xBE, 0x8D, 0x8E, 0x9D) and a1 == 0x00 and a2 in (0x9E, 0x9F):
        hits.append((off + 0x10, op, prg[off+1] | (prg[off+2] << 8)))
print(len(hits))
for f, op, addr in hits:
    print('  f 0x%05X op=%02X $%04X' % (f, op, addr))