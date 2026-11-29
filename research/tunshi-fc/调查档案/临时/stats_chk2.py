import glob
ROM=glob.glob('D:/Desktop/*.nes')[0]
data=open(ROM,'rb').read()
for off,ln,lab in [(0x32435,0x60,'bank12 0x32435'),(0x344E6,0x60,'bank13 0x344E6'),(0x65006,0x60,'bank25 0x65006'),(0x4685F,0x60,'bank17 0x4685F')]:
    print('== %s'%lab)
    for i in range(0,ln,12):
        r=data[off+i:off+i+12]
        v=[r[j]|(r[j+1]<<8) for j in range(0,11,2)]
        print('  %05X  %s   u16=%s'%(off+i,' '.join('%02X'%b for b in r),v))
    print()
