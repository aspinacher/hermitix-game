# -*- coding: utf-8 -*-
# U-05 step4: $C6D0-$C760 切页机制 + $C1xx 区
import sys, glob
sys.path.insert(0, 'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
ROM = glob.glob('D:/Desktop/*.nes')[0]
data = open(ROM, 'rb').read()
prg = data[0x10:]
def dis(a, b):
    out = []
    while a < b:
        d = R.decode(prg, 39*0x4000 + (a-0xC000), a)
        if d is None:
            out.append('%04X: ??' % a); a += 1; continue
        out.append(R.fmt_insn(d)); a += d['length']
    return out
print('=== $C6D0-$C760 ===')
for l in dis(0xC6D0, 0xC760): print(l)