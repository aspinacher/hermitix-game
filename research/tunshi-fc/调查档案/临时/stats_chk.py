import glob
ROM = glob.glob('D:/Desktop/*.nes')[0]
data = open(ROM, 'rb').read()
for off,ln,lab in [(0x42709,0x100,'bank16 0x42709'),(0x3448A,0x100,'bank13 0x3448A'),(0x3C009,0x100,'bank14 0x3C009'),(0x40D09,0x80,'bank16 0x40D09')]:
    print('== %s' % lab)
    for i in range(0,ln,16):
        print('  %05X  %s'%(off+i,' '.join('%02X'%b for b in data[off+i:off+i+16])))
    print()
