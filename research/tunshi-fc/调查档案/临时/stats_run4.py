# -*- coding: utf-8 -*-
# U-05 step11: 试玩 + hook 文本渲染，抓剧情文本记录
import sys, glob, json
from collections import Counter, OrderedDict
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
from play import parse_script
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()

FR = int(sys.argv[1]) if len(sys.argv) > 1 else 900
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else ''
nes = NES(raw, trace=False)
nes.btn_script = parse_script(SCRIPT)

idx_calls = []
glyph_ev = []
latin_ev = []
orig_step = nes.step
def step2():
    pc = nes.pc
    if pc == 0xC00B:
        idx_calls.append((nes.frame, nes.y, nes.ram[0x6621 + nes.y]))
    elif pc == 0xC04E:
        lo, hi = nes.ram[0xF3], nes.ram[0xF4]
        ptr = lo | (hi << 8)
        r6, r7 = nes.r[6], nes.r[7]
        if 0xA000 <= ptr < 0xC000:
            foff = r7*0x2000 + (ptr - 0xA000)
        elif 0x8000 <= ptr < 0xA000:
            foff = r6*0x2000 + (ptr - 0x8000)
        else:
            foff = None
        glyph_ev.append((nes.frame, nes.y, ptr, r6, r7, foff))
    elif pc == 0xC024:
        lo, hi = nes.ram[0xF3], nes.ram[0xF4]
        latin_ev.append((nes.frame, nes.y, lo | (hi << 8), nes.r[6], nes.r[7]))
    orig_step()
nes.step = step2
ok = nes.run_frames(FR)
print('run ok=%s frame=%d idx=%d glyph=%d latin=%d' % (ok, nes.frame, len(idx_calls), len(glyph_ev), len(latin_ev)))

print()
print('=== 记录索引调用（前 60） ===')
for t in idx_calls[:60]:
    print('  f%-4d Y=%3d idx=%3d(0x%02X)' % (t[0], t[1], t[2], t[2]))
print('=== 不同 idx 计数 ===')
c = Counter(t[2] for t in idx_calls)
print(' '.join('%02X:%d' % (k, v) for k, v in sorted(c.items())))

print()
print('=== 字形渲染事件（帧序，去重 ptr） ===')
seen = OrderedDict()
for f, y, ptr, r6, r7, foff in glyph_ev:
    seen.setdefault((ptr, r6, r7, foff), []).append(f)
for k, frames in seen.items():
    ptr, r6, r7, foff = k
    b = nes.prg[foff:foff+0x20] if foff is not None else b''
    print('ptr=$%04X (r6=%d r7=%d) f0x%05X frames=%s..%s n=%d' % (ptr, r6, r7, foff or -1, frames[0], frames[-1], len(frames)))
    print('   %s' % ' '.join('%02X' % x for x in b))

print()
print('=== WRAM $6621 前 48 @末帧 ===')
print(' '.join('%02X' % b for b in nes.ram[0x6621-0x0:0x6621+48]) if False else
      ' '.join('%02X' % nes.read(0x6621+i) for i in range(48)))
print('=== $4A/$4B/$4C/$AA/$F3/$F4 ===', [nes.read(z) for z in (0x4A, 0x4B, 0x4C, 0xAA, 0xF3, 0xF4)])
json.dump({'idx': idx_calls[:600], 'glyph': glyph_ev[:800], 'latin': latin_ev[:400]},
          open('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/run4.json', 'w'))