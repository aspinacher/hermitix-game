# -*- coding: utf-8 -*-
import sys, glob
path = glob.glob('D:/Desktop/*.nes')[0]
data = open(path,'rb').read()
print('=== FILE offsets 0x31880-0x31A20 (bank12 menu string region) ===')
for i in range(0x31880, 0x31A20, 16):
    print('  f 0x%X: %s' % (i, ' '.join('%02X'%x for x in data[i:i+16])))
print()
print('=== FILE offsets 0x31890-0x318B0 alone ===')
print('  ', ' '.join('%02X'%x for x in data[0x31898:0x31898+24]))
