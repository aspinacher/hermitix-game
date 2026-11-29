import glob, hashlib, sys
ROM = glob.glob('D:/Desktop/*.nes')[0]
data = open(ROM, 'rb').read()
assert len(data) == 655376

def dump(foff, ln, label=''):
    print('== %s file 0x%05X-0x%05X (%dB)' % (label, foff, foff+ln-1, ln))
    for i in range(0, ln, 16):
        print('  %05X  %s' % (foff+i, ' '.join('%02X' % b for b in data[foff+i:foff+i+16])))

dump(0x31800, 0x300, 'bank12 wide context')