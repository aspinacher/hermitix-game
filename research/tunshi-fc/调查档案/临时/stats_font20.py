# -*- coding: utf-8 -*-
import sys, glob
path = glob.glob('D:/Desktop/*.nes')[0]
data = open(path,'rb').read()
PGSZ=0x2000
BASE = 0x10 + 14*PGSZ + 0x1800
for i in (0x09,0x17,0x10,0x12,0x13):
    g = data[BASE+i*32:BASE+i*32+32]
    print('0x%02X f 0x%X: %s' % (i, BASE+i*32, ' '.join('%02X'%x for x in g)))
