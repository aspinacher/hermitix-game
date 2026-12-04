# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
print('=== FILE offsets 0x31880-0x31A20 (bank12 menu string region) ===')
for i in range(0x31880, 0x31A20, 16):
    print('  f 0x%X: %s' % (i, ' '.join('%02X'%x for x in data[i:i+16])))
print()
print('=== FILE offsets 0x31890-0x318B0 alone ===')
print('  ', ' '.join('%02X'%x for x in data[0x31898:0x31898+24]))
