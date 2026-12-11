# -*- coding: utf-8 -*-
# 反汇编 $D92B(网格读)/$D7CD/$D7ED(bank切换)/$FA11(例程后半)。
import os, re
ROOT = "D:/WorkSpace/hermitix-game"
nes = open(os.path.join(ROOT, "tools", "map_work", "history_ref", "nesemu.py"), encoding="utf-8").read()
ops = {}
for m in re.finditer(r"0x([0-9A-F]{2}):\('([A-Z]{2,4})','(\w+)',(\d+)\)", nes):
    ops[int(m.group(1), 16)] = (m.group(2), m.group(3), int(m.group(4)))
bank = open(os.path.join(ROOT, "rotk-myriad", "extracted", "bank_fixed_c000.bin"), "rb").read()

def disasm(start_cpu, length):
    off = start_cpu - 0xC000
    out = []
    i = off
    while i < off + length and i < len(bank):
        op = bank[i]
        if op not in ops:
            out.append((i, ".byte $%02X" % op, 1)); i += 1; continue
        mn, mode, cyc = ops[op]
        if mode == 'imp': text = mn; size = 1
        elif mode == 'acc': text = mn + ' A'; size = 1
        elif mode == 'imm': text = '%s #$%02X' % (mn, bank[i+1]); size = 2
        elif mode == 'zp': text = '%s $%02X' % (mn, bank[i+1]); size = 2
        elif mode == 'zpx': text = '%s $%02X,X' % (mn, bank[i+1]); size = 2
        elif mode == 'zpy': text = '%s $%02X,Y' % (mn, bank[i+1]); size = 2
        elif mode == 'abs': text = '%s $%04X' % (mn, bank[i+1] | (bank[i+2]<<8)); size = 3
        elif mode == 'abx': text = '%s $%04X,X' % (mn, bank[i+1] | (bank[i+2]<<8)); size = 3
        elif mode == 'aby': text = '%s $%04X,Y' % (mn, bank[i+1] | (bank[i+2]<<8)); size = 3
        elif mode == 'ind': text = '%s ($%04X)' % (mn, bank[i+1] | (bank[i+2]<<8)); size = 3
        elif mode == 'izx': text = '%s ($%02X,X)' % (mn, bank[i+1]); size = 2
        elif mode == 'izy': text = '%s ($%02X),Y' % (mn, bank[i+1]); size = 2
        elif mode == 'rel':
            tgt = start_cpu + (i - off) + 2 + (bank[i+1] - 256 if bank[i+1] > 127 else bank[i+1])
            text = '%s $%04X' % (mn, tgt & 0xFFFF); size = 2
        else: text = mn + '?' + mode; size = 1
        out.append((i, text, size))
        i += size
    return out

for name, start, ln in [("D92B 网格读", 0xD92B, 90), ("D7CD", 0xD7CD, 33), ("D7ED", 0xD7ED, 33), ("FA11 例程后半", 0xFA11, 80)]:
    print("==== " + name + " ====")
    for off, text, size in disasm(start, ln):
        print("$%04X: %s" % (off + 0xC000, text))
    print()