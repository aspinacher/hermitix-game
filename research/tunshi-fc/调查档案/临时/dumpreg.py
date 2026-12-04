import glob, hashlib, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
assert hashlib.sha256(open(ROM, 'rb').read()).hexdigest().startswith('5277e958')
prg = open(ROM, 'rb').read()

targets = [
    (0x368E7, 0x80, 8),
    (0x3BE23, 0x80, 14),
    (0x43DE8, 0x80, 4),
    (0x46FCE, 0x60, 6),
    (0x474E0, 0x40, 4),
    (0x49488, 0x80, 12),
    (0x4B61F, 0x60, 6),
    (0x4B87B, 0x58, 4),
    (0x4CD95, 0x40, 4),
    (0x4D9BB, 0x40, 16),
    (0x7BD99, 0x40, 24),
    (0x7D7CD, 0x30, 6),
]
for foff, ln, L in targets:
    data = prg[foff:foff + ln]
    bank = (foff - 0x10) // 0x4000
    boff = (foff - 0x10) % 0x4000
    print('=== file 0x%05X  bank%02d boff=0x%04X cpu=$%04X  stride=%d  len=%d' %
          (foff, bank, boff, 0x8000 + boff, L, ln))
    for i in range(0, ln, 16):
        print('  %05X  %s' % (foff + i, ' '.join('%02X' % b for b in data[i:i + 16])))
    print('  rows(stride %d):' % L)
    for r in range(0, ln // L):
        row = data[r * L:(r + 1) * L]
        print('    r%02d  %s   u16LE=%s' % (r, ' '.join('%02X' % b for b in row),
              [row[j] | (row[j+1] << 8) for j in range(0, L - 1, 2)]))
    print()