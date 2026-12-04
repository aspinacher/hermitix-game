# 只读扫描：全 40 bank 放宽版 RPG 定长记录检测
# 判据（相对 recdet.py 放宽）：
#   stride L in {4,6,8,10,12,14,16,18,20,24}
#   行数 >= 20
#   >=85% 的字节 < 100   （属性类数值）
#   至少 1 列存在 >=6 个不同取值  （非常数列）
# 不要求首列为顺序 ID。
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool

import glob, hashlib
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
assert hashlib.sha256(open(ROM, 'rb').read()).hexdigest().startswith('5277e958'), ROM
prg = bytearray(open(ROM, 'rb').read()[0x10:])

STRIDES = [4, 6, 8, 10, 12, 14, 16, 18, 20, 24]
out = []
for off in range(0, len(prg) - 24 * 40, 1):
    b = prg[off]                     # 先快速预筛：本字节小值才值得算
    if b >= 100:
        continue
    for L in STRIDES:
        # 以 off 为起点，向后能放多少行
        n = (len(prg) - off) // L
        if n < 20:
            continue
        # 限制窗口：最多 300 行，避免整段刷屏
        w = min(n, 300)
        block = prg[off:off + w * L]
        small = sum(1 for x in block if x < 100)
        if small < 0.85 * w * L:
            continue
        # 列多样性
        vary = 0
        for c in range(L):
            col = set(block[c::L])
            if len(col) >= 6:
                vary += 1
        if vary == 0:
            continue
        bank = off // 0x4000
        boff = off % 0x4000
        out.append((L, w, vary, off, bank, boff))
        break   # 同一 off 只报最小 stride

# 去重：若 A 区间被 B 完全覆盖且 B 行数更多，保留 B
out.sort(key=lambda t: -t[1])
print('raw hits', len(out))
for L, w, vary, off, bank, boff in out[:120]:
    print('L=%2d rows=%3d varycols=%2d  file=0x%05X bank%02d boff=0x%04X  cpu=$%04X' %
          (L, w, vary, off + 0x10, bank, boff, 0x8000 + boff))