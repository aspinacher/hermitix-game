import glob, hashlib, sys
sys.path.insert(0, 'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
ROM = glob.glob('D:/Desktop/*.nes')[0]
data = open(ROM, 'rb').read()
print('sha256', hashlib.sha256(data).hexdigest())
print('size', len(data))
assert len(data) == 655376
prg = data[0x10:]

def dump(foff, ln, label=''):
    print('== %s file 0x%05X-0x%05X (%dB)' % (label, foff, foff+ln-1, ln))
    for i in range(0, ln, 16):
        print('  %05X  %s' % (foff+i, ' '.join('%02X' % b for b in data[foff+i:foff+i+16])))

dump(0x31898, 128, 'bank12 menu strings (team-lead hint)')
dump(0x31860, 0x38, 'bank12 pre-context')