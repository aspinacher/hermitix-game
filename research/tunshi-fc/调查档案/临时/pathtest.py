import os, glob, unicodedata
real = glob.glob('D:/Desktop/*.nes')[0]
name = os.path.basename(real)
lit = 'D:/Desktop/吞食天地2 诸葛孔明传.nes'
print('real name bytes :', os.fsencode(name))
print('lit   name bytes:', os.fsencode('吞食天地2 诸葛孔明传.nes'))
print('equal:', os.fsencode(name) == os.fsencode('吞食天下2 诸葛孔明传.nes'.replace('天', '天')))
print('NFC equal:', unicodedata.normalize('NFC', name) == unicodedata.normalize('NFC', '吞食天下2 诸葛孔明传.nes'.replace('天', '天')))
print('exists lit:', os.path.exists(lit))