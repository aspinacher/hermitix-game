import os, glob, unicodedata
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

real = glob.glob(romcfg.resolve_rom('original'))[0]
name = os.path.basename(real)
lit = romcfg.resolve_rom('original')
print('real name bytes :', os.fsencode(name))
print('lit   name bytes:', os.fsencode('吞食天地2 诸葛孔明传.nes'))
print('equal:', os.fsencode(name) == os.fsencode('吞食天下2 诸葛孔明传.nes'.replace('天', '天')))
print('NFC equal:', unicodedata.normalize('NFC', name) == unicodedata.normalize('NFC', '吞食天下2 诸葛孔明传.nes'.replace('天', '天')))
print('exists lit:', os.path.exists(lit))