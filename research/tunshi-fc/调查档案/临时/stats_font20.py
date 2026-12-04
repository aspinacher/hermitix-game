# -*- coding: utf-8 -*-
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
BASE = 0x10 + 14*PGSZ + 0x1800
for i in (0x09,0x17,0x10,0x12,0x13):
    g = data[BASE+i*32:BASE+i*32+32]
    print('0x%02X f 0x%X: %s' % (i, BASE+i*32, ' '.join('%02X'%x for x in g)))
