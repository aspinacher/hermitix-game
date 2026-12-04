# 只读：汇总"已排除区间"证据 —— 每 bank 的代码覆盖/文本/长u16 run/未分类占比
import glob, hashlib, pickle, csv, sys, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
assert hashlib.sha256(open(ROM, 'rb').read()).hexdigest().startswith('5277e958')
prg = bytearray(open(ROM, 'rb').read()[0x10:])
NP = len(prg)

cover = pickle.load(open('cover.pkl', 'rb'))
code = bytearray(NP)
notcov = set(range(40))
for b, d in cover.items():
    notcov.discard(b)
    for a in d:
        if b == 39 or a >= 0xC000:
            code[39 * 0x4000 + (a - 0xC000)] = 1
        else:
            code[b * 0x4000 + (a - 0x8000)] = 1
print('banks with <30 disassembled insns (coverage unknown):', sorted(notcov))

txt = bytearray(NP)
with open('D:/workspace/hermitix-game/research/tunshi-fc/数据表/text-runs.csv', newline='', encoding='utf-8') as f:
    for row in csv.DictReader(f):
        foff = int(row['file_off'], 16) + 0x10
        ln = int(row['length'])
        if 0 <= foff < NP:
            for i in range(min(ln, NP - foff)):
                txt[foff + i] = 1

# 长 u16 run（>=64 连续两字节不同值且高字节 != FF）
u16 = bytearray(NP)
i = 0
while i < NP - 1:
    if prg[i] != prg[i+1] and prg[i+1] != 0xFF and prg[i] < 0x08:
        j = i
        while j < NP - 1 and prg[j] != prg[j+1] and prg[j+1] != 0xFF and prg[j] < 0x08:
            j += 2
        if j - i >= 64:
            for k in range(i, j):
                u16[k] = 1
        i = j
    else:
        i += 1

print('bank  code%  txt%  u16run%  other%   (%% of 16384B)')
tot = [0, 0, 0, 0]
for b in range(40):
    lo, hi = b * 0x4000, (b + 1) * 0x4000
    c = sum(code[lo:hi]); t = sum(txt[lo:hi]); u = sum(u16[lo:hi])
    o = 16384 - len(set(range(lo, hi)) - set())  # placeholder
    # 重新精确计算 other
    other = 0
    for k in range(lo, hi):
        if not (code[k] or txt[k] or u16[k]):
            other += 1
    for k, v in ((c, 0), (t, 1), (u, 2), (other, 3)):
        pass
    tot[0] += c; tot[1] += t; tot[2] += u; tot[3] += other
    print('%2d   %5.1f %5.1f %6.1f %6.1f' % (b, 100*c/16384, 100*t/16384, 100*u/16384, 100*other/16384))
print('TOTAL %5.1f %5.1f %6.1f %6.1f' % tuple(100*x/NP for x in tot))