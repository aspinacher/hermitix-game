# 只读：对全部已定位表做磁盘核验 dump，输出 hex + 结构化解译
import glob, hashlib
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
assert hashlib.sha256(open(ROM, 'rb').read()).hexdigest().startswith('5277e958')
prg = open(ROM, 'rb').read()

# (id, file_off, length, note)
TABLES = [
    ('T1',  0x9FF51, 31, 'ladder step3'),
    ('T2',  0x9FF70, 35, 'ladder step6'),
    ('T3',  0x9E52A, 48, 'u16 LE 24'),
    ('T4',  0x9E6AA, 8,  'u16 LE 4'),
    ('T5',  0x9E8A2, 96, 's8 96'),
    ('T6',  0x9E4E9, 6,  '3x3'),
    ('T7',  0x9E458, 21, 'ptr lo/hi pair'),
    ('T9',  0x9E58E, 70, 'mixed'),
    ('T10a', 0x46616, 64, 'sprite delta cluster'),
    ('T11a', 0x464CE, 32, 'ptr lo'),
    ('T11b', 0x464D0, 32, 'ptr hi'),
    ('T12', 0x45E30, 64, 'u16 LE ptr'),
    ('T13', 0x2C969, 80, 'u16 LE desc'),
    ('T14', 0x52281, 112, 'u8'),
    ('T15', 0x51BA2, 96, 'u8'),
    ('T16', 0x52258, 10, 'bitmask'),
    ('T17', 0x7BB76, 128, 'u8 delta'),
]
for tid, off, ln, note in TABLES:
    d = prg[off:off+ln]
    print('== %s file 0x%05X-0x%05X  (%dB)  %s' % (tid, off, off+ln-1, ln, note))
    for i in range(0, ln, 16):
        print('   %05X  %s' % (off+i, ' '.join('%02X' % b for b in d[i:i+16])))
    print()