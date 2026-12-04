# -*- coding: utf-8 -*-
# U-05 step16: 记录码屏 NT + 字形反查 + hook $C000
import sys, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
data = raw
FONT = 0x1D810
ref = {}
for g in range(256):
    b = data[FONT + g*32: FONT + g*32 + 32]
    for k in range(4):
        ref.setdefault(bytes(b[k*8:(k+1)*8]), set()).add((g, k))

nes = NES(raw, trace=False)
nes.btn_script = parse_script('200:8:8,340:8:8,480:8:8,620:1:8,700:1:8')
c000 = []
orig_step = nes.step
def step2():
    if nes.pc == 0xC00B or nes.pc == 0xC04E:
        c000.append((nes.frame, nes.pc, nes.y, nes.ram[0xF3], nes.ram[0xF4], nes.r[6], nes.r[7]))
    orig_step()
nes.step = step2
ok = nes.run_frames(760)
print('frame=%d  $C000 calls=%d' % (nes.frame, len(c000)))
for t in c000[:20]:
    print('   f%d pc=%04X Y=%d ptr=$%02X%02X r6=%d r7=%d' % (t[0], t[1], t[2], t[4], t[3], t[5], t[6]))

PT = 0x1000 if (nes.ctrl & 0x10) else 0x0000
print('ctrl=%02X bg PT=%04X r6=%d r7=%d' % (nes.ctrl, PT, nes.r[6], nes.r[7]))
print('=== NT0 rows with content ===')
for r in range(30):
    row = list(nes.vram[r*32:(r+1)*32])
    if all(v in (0x0A, 0x00) for v in row): continue
    print('r%2d %s' % (r, ' '.join('%02X' % v for v in row)))
print()
print('=== tile → font 组匹配 ===')
for r in range(30):
    row = list(nes.vram[r*32:(r+1)*32])
    line = []
    for v in row:
        if v in (0x0A, 0x00):
            line.append('..'); continue
        p0 = bytes(nes.chrram[PT + v*16: PT + v*16 + 8])
        p1 = bytes(nes.chrram[PT + v*16 + 8: PT + v*16 + 16])
        h = ref.get(p0)
        if h:
            line.append('G%s' % '/'.join('%02X.%d' % x for x in sorted(h)))
        else:
            line.append('t%02X[%s|%s]' % (v, ' '.join('%02X' % x for x in p0), ' '.join('%02X' % x for x in p1)))
    print('r%2d %s' % (r, ' '.join(line)))