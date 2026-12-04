# -*- coding: utf-8 -*-
# U-05 step14: 按过 START 后的标题屏 NT dump + tile→字型反查
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script('150:8:5')
ok = nes.run_frames(400)
print('frame', nes.frame, 'ctrl=%02X mask=%02X' % (nes.ctrl, nes.mask))
for pg in (0, 0x400):
    if pg == 0x400 and not any(nes.vram[pg:pg+0x3C0]):
        print('=== NT page 1 all zero ==='); continue
    print('=== NT page %d ===' % (pg//0x400))
    for r in range(30):
        row = nes.vram[pg + r*32: pg + r*32 + 32]
        print('%2d %s' % (r, ' '.join('%02X' % v for v in row)))
print('bg PT =', hex(0x1000 if nes.ctrl & 0x10 else 0))
print('r6=%d r7=%d' % (nes.r[6], nes.r[7]))
