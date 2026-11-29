import glob
ROM=glob.glob('D:/Desktop/*.nes')[0]
data=open(ROM,'rb').read()
for i in range(0x31B00,0x31C40,16):
    print('  %05X  %s'%(i,' '.join('%02X'%b for b in data[i:i+16])))
