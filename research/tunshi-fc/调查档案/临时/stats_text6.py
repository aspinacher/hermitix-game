# -*- coding: utf-8 -*-
# U-05 step10: page54/55 记录区带注释 dump（已知字形号→汉字）
import glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
LO = 0x6DE10; HI = 0x6DF10; B55 = 0x6E010
lo = data[LO:LO+256]; hi = data[HI:HI+256]
ptrs = [lo[i] | hi[i] << 8 for i in range(256)]

KNOWN = {0x10: '请', 0x11: '输', 0x12: '入', 0x13: '你', 0x14: '的', 0x15: '记', 0x16: '录',
         0x17: '码', 0x18: '天', 0x19: '地', 0x1A: '二', 0x1B: '诸', 0x1C: '王', 0x1D: '雨',
         0x1E: '秋', 0x1F: '冬', 0x20: '十', 0x21: '月', 0x22: '年', 0x23: '卅', 0x74: '?',
         0x76: '?', 0x7B: '甘', 0x84: '酉', 0x85: '醉'}
def ch(b):
    return KNOWN.get(b, '[%02X]' % b)

print('=== 记录区带注释 dump（f 0x6E0F0 起） ===')
for i, p in enumerate(ptrs[:0x90]):
    f = B55 + (p - 0xA000)
    j = f
    while j < f + 0x30 and data[j] != 0xFF:
        j += 1
    b = data[f:j+1]
    ann = ' '.join(ch(x) if x in KNOWN else '%02X' % x for x in b)
    print('rec[%3d] $%04X f0x%05X n=%2d | %s' % (i, p, f, len(b), ann))