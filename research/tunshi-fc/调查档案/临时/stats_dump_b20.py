import glob, hashlib
ROM = glob.glob('D:/Desktop/*.nes')[0]
data = open(ROM, 'rb').read()

def dump(foff, ln, label=''):
    print('== %s file 0x%05X-0x%05X (%dB)' % (label, foff, foff+ln-1, ln))
    for i in range(0, ln, 16):
        print('  %05X  %s' % (foff+i, ' '.join('%02X' % b for b in data[foff+i:foff+i+16])))

dump(0x52A80, 0x180, 'bank20 0x52A80 (L=6 candidate)')
dump(0x3AA40, 0x80, 'bank14 0x3AA40')
dump(0x715C0, 0x80, 'bank28 0x715C0')
dump(0x4EBC0, 0x80, 'bank19 0x4EBC0')