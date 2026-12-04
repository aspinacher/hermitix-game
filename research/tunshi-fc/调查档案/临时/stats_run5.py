# -*- coding: utf-8 -*-
# U-05 step12: 试玩截图（多帧），供目视判读屏幕文字
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
import render
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
FR = int(sys.argv[1]); SCRIPT = sys.argv[2] if len(sys.argv) > 2 else ''
OUT = sys.argv[3] if len(sys.argv) > 3 else 'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/u05_'
marks = [int(x) for x in sys.argv[4].split(',')] if len(sys.argv) > 4 else []
nes = NES(raw, trace=False)
nes.btn_script = parse_script(SCRIPT)
done = set()
def cb(nes):
    if nes.frame in marks or nes.frame == FR:
        if nes.frame in done: return
        done.add(nes.frame)
        w, h, rgb = render.compose_screen(nes, scale=3)
        p = '%sframe%04d.png' % (OUT, nes.frame)
        render.write_png(p, w, h, rgb)
        print('wrote %s ctrl=%02X mask=%02X scroll=%d,%d r6=%d r7=%d' % (p, nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y, nes.r[6], nes.r[7]))
ok = nes.run_frames(FR, on_frame=cb)
print('done ok=%s frame=%d' % (ok, nes.frame))
