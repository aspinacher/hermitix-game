#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描：定长记录「阶梯列」检测（修正：全窗口滑动）。"""
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
MINR = 12
WANT = (16, 24, 32, 48, 64)

def scan(LO, HI, Ls, minfrac=0.90):
    out = []
    for L in Ls:
        for f in range(L):
            seq = prg[LO+f : HI : L]
            m = len(seq)
            if m < MINR:
                continue
            nd = [0]*m
            eq = [0]*m
            for i in range(1, m):
                if seq[i] >= seq[i-1]:
                    nd[i] = 1
                    if seq[i] == seq[i-1]:
                        eq[i] = 1
            pnd = [0]*(m+1); peq = [0]*(m+1)
            for i in range(m):
                pnd[i+1] = pnd[i]+nd[i]
                peq[i+1] = peq[i]+eq[i]
            for W in WANT:
                if W > m:
                    continue
                need = minfrac*(W-1)
                # sliding
                s = 0
                for i in range(0, m-W+1):
                    d = pnd[i+W]-pnd[i+1]
                    e = peq[i+W]-peq[i+1]
                    if d >= need and e < (W-1)*0.95:
                        addr = LO+f+i*L
                        out.append((W, addr, L, f, d, e))
                        s += 1
                        if s > 200:
                            break
    return out

res = scan(0, N, [4,6,8,10,12,16,20,24,32])
print('候选数', len(res))
# 合并：同 (L,f) 相邻地址聚成区间
res.sort(key=lambda r: (r[2], r[3], r[1]))
groups = []
for W, a, L, f, d, e in res:
    if groups and groups[-1][2] == L and groups[-1][3] == f and a - groups[-1][1] <= L*W*2:
        groups[-1][1] = a
        groups[-1][0] = max(groups[-1][0], W)
    else:
        groups.append([W, a, L, f])
groups.sort(key=lambda g: -g[0])
print('=== 阶梯列区间（W 降序）前 70 ===')
for W, a, L, f in groups[:70]:
    print(' L=%2d col=%2d  0x%05X-0x%05X bank%02d boff 0x%04X  W>=%d' % (
        L, f, 0x10+a, 0x10+a+L*(W-1), a//0x4000, a%0x4000, W))