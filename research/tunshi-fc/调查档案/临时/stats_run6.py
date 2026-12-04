# -*- coding: utf-8 -*-
# U-05 step13: 标题屏 NT dump（找文本瓦片号→字形号映射）
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
import render
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
nes = NES(raw, trace=False)
nes.btn_script = parse_script('')
ok = nes.run_frames(300)
print('frame', nes.frame, 'ctrl=%02X' % nes.ctrl)
for pg in (0, 0x400):
    print('=== NT page %d ===' % (pg//0x400))
    for r in range(30):
        row = nes.vram[pg + r*32: pg + r*32 + 32]
        print('%2d %s' % (r, ' '.join('%02X' % v for v in row)))
print('attr0', ' '.join('%02X' % v for v in nes.vram[0x3C0:0x400]))
print('pt(bg) =', hex(0x1000 if nes.ctrl & 0x10 else 0))
