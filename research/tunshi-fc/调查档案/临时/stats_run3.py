# -*- coding: utf-8 -*-
# U-05 step7: hook CHR 上传引擎入口 $C5B2/$C5BB/$C5C4，抓所有上传的源/目标/长度
import sys, glob, json
from collections import Counter, OrderedDict
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
raw = open(ROM, 'rb').read()
nes = NES(raw, trace=False)

uploads = []    # dict(frame, entry, A(mode), X(cnt), Y(hi), p10, p11, r6, r7, ppu)
pc_c = Counter()
orig_step = nes.step

def step2():
    pc = nes.pc
    if pc == 0xC5B2 or pc == 0xC5BB or pc == 0xC5C4 or pc == 0xC580:
        uploads.append(dict(frame=nes.frame, entry=pc, A=nes.a, X=nes.x, Y=nes.y,
                            p10=nes.ram[0x10], p11=nes.ram[0x11], p12=nes.ram[0x12],
                            p13=nes.ram[0x13], p14=nes.ram[0x14],
                            r6=nes.r[6], r7=nes.r[7]))
    pc_c[pc] += 1
    orig_step()
nes.step = step2

N = int(sys.argv[1]) if len(sys.argv) > 1 else 240
ok = nes.run_frames(N)
print('run ok=%s frame=%d  upload-calls=%d' % (ok, nes.frame, len(uploads)))

# 去重：(entry, A, X, Y, p10, p11, p12, p13, p14)
seen = OrderedDict()
for u in uploads:
    k = (u['entry'], u['A'], u['X'], u['Y'], u['p10'], u['p11'], u['p12'], u['p13'], u['p14'], u['r6'], u['r7'])
    seen.setdefault(k, []).append(u['frame'])
print()
print('=== 唯一上传参数组合 %d 种 ===' % len(seen))
for k, frames in seen.items():
    entry, A, X, Y, p10, p11, p12, p13, p14, r6, r7 = k
    src = p10 | (p11 << 8)
    mode = A & 0x0F
    # 目标 PPU 地址
    ppu = (p13 << 8) | (p14 & 0xF0)
    print('ent=$%04X A=$%02X(mode$%X) X=%d cnt? Y=$%02X p10=$%02X p11=$%02X p12=$%02X p13=$%02X p14=$%02X'
          % (entry, A, mode, X, Y, p10, p11, p12, p13, p14))
    print('   src=$%04X  PPU=$%04X  r6=%d r7=%d  frames=%s..%s (n=%d)'
          % (src, ppu, r6, r7, frames[0], frames[-1], len(frames)))
    # 源数据文件偏移
    try:
        off = nes.prg_off(src)
        print('   src file=0x%05X  first16=%s' % (off, ' '.join('%02X' % b for b in nes.prg[off:off+16])))
    except Exception as e:
        print('   src file err', e)

print()
print('=== $C000-$C0C0 / $C0C0-$C400 是否被执行 ===')
for lo, hi in ((0xC000, 0xC0C0), (0xC0C0, 0xC400), (0xC400, 0xC600), (0xC600, 0xC680)):
    tot = sum(v for k, v in pc_c.items() if lo <= k < hi)
    print('  $%04X-$%04X : %d' % (lo, hi, tot))
json.dump(uploads, open('D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/run3_uploads.json', 'w'))