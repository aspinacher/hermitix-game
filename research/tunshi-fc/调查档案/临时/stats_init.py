import glob, hashlib, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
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