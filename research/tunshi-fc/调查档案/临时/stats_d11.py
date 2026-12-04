import glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
B = 0x10 + 11*0x4000
def d(cpu, ln):
    f = B + cpu - 0x8000
    print('== bank11 $%04X file 0x%05X-%05X' % (cpu, f, f+ln-1))
    for i in range(0, ln, 16):
        print('  $%04X %05X  %s' % (cpu+i, f+i, ' '.join('%02X'%b for b in data[f+i:f+i+16])))
d(0x8900, 0x100)
d(0x8A00, 0x80)
