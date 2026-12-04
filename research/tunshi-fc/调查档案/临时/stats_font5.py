# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
prg = data[0x10:]
TARGETS = [0xC580, 0xC5B2, 0xC5BB, 0xC5C4, 0xC568, 0xC535, 0xC5B1]
for t in TARGETS:
    pat = bytes([0x20, t & 0xFF, t >> 8])
    hits = []
    i = 0
    while True:
        i = prg.find(pat, i)
        if i < 0: break
        hits.append(i); i += 1
    print('JSR $%04X : %d raw hits' % (t, len(hits)))
    for h in hits:
        bank = (h - (0x10 if h < 0 else 0)) // 0x4000
        # prg offset mapping: file = 0x10 + prg_off ; bank = prg_off // 0x4000
        b = h // 0x4000
        inbank = h - b*0x4000
        cpu = 0xC000 + inbank if b == 39 else (0x8000 + inbank if True else 0)
        kind = 'FIXED(bank39)' if b == 39 else 'bank%d' % b
        print('   prg 0x%X  file 0x%X  %s cpu ~ $%04X' % (h, h+0x10, kind, cpu))
