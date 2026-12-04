# -*- coding: utf-8 -*-
# U-05 step6: PC 普查 + 屏幕内容
import sys, glob
from collections import Counter
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
nes = NES(raw, trace=False)
pc_c = Counter()
orig_step = nes.step
def step2():
    pc_c[nes.pc] += 1
    orig_step()
nes.step = step2
N = int(sys.argv[1]) if len(sys.argv) > 1 else 180
ok = nes.run_frames(N)
print('run ok=%s frame=%d' % (ok, nes.frame))
print('distinct PC =', len(pc_c), 'total steps', sum(pc_c.values()))
print('=== top 40 PC ===')
for pc, v in pc_c.most_common(40):
    print('  $%04X : %d' % (pc, v))
print('=== $C0xx 区出现次数 ===')
c0 = [(pc, v) for pc, v in pc_c.items() if 0xC000 <= pc < 0xC800]
c0.sort()
for pc, v in c0[:80]:
    print('  $%04X : %d' % (pc, v))
print('=== NT0 (tile idx) frame %d ===' % nes.frame)
for r in range(30):
    print('%2d %s' % (r, ' '.join('%02X' % nes.vram[r*32+c] for c in range(32))))
print('=== ctrl/mask/scroll ===', hex(nes.ctrl), hex(nes.mask), nes.scroll_x, nes.scroll_y)
print('=== r[] =', nes.r)