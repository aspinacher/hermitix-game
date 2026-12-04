# -*- coding: utf-8 -*-
# 反汇编 bank28 文件 0x7109A 记录码输入例程，顺藤摸到提示串绘制
import glob, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool
R = romtool
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:0x10+512*1024]

def cpu_of(bank, foff):
    # bank28 固定到 $8000 (28*2=56 -> 0x8000)
    base = 0x8000 + (bank*2)*0x2000
    return base + (foff - (0x10 + bank*0x4000))

def dis(bank, start_foff, length, label=''):
    cpu = cpu_of(bank, start_foff)
    print('=== %s bank%d file 0x%X cpu $%04X ===' % (label, bank, start_foff, cpu))
    off = 0x10 + bank*0x4000 + (start_foff - (0x10 + bank*0x4000))
    off = start_foff - 0x10 - bank*0x4000 + 0x10 + bank*0x4000  # keep simple
    off = start_foff
    a = cpu
    end = start_foff + length
    while off < end:
        # translate prg offset
        prg_off = off - 0x10
        if R.OPS.get(prg[prg_off]) is None:
            print('  $%04X: %02X  ???' % (a, prg[prg_off]))
            off += 1; a += 1; continue
        d = R.decode(prg, prg_off, a)
        if d is None:
            print('  $%04X: %02X  ???' % (a, prg[prg_off]))
            off += 1; a += 1; continue
        print('  $%04X: %-14s %s' % (a, ' '.join('%02X'%b for b in d['bytes']), R.fmt_insn(d)))
        off += d['length']; a += d['length']

dis(28, 0x7109A, 0x140, 'recordcode-input')
