import glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=glob.glob(romcfg.resolve_rom('original'))[0]
data=open(ROM,'rb').read()
for i in range(0x31B00,0x31C40,16):
    print('  %05X  %s'%(i,' '.join('%02X'%b for b in data[i:i+16])))
