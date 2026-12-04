#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描：定长记录结构探测。
度量：stride-L 自匹配密度（data[i]==data[i+L]）。高密度 = 存在周期 L 的记录/瓦片结构。
对每个 L，取窗口 256B，用前缀和 O(1) 求密度，输出高密度区间。"""
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
WIN = 256
MINW = 32   # 至少需要 32 个数据点的比较

def runs_of_high(L, thr):
    """返回 [(start,end,density)] start/end 为 prg 内偏移，>=MINW 个比较点"""
    # match indicator
    m = [0]*(N)
    for i in range(L, N):
        if prg[i] == prg[i-L]:
            m[i] = 1
    # prefix
    ps = [0]*(N+1)
    acc = 0
    for i in range(N):
        acc += m[i]
        ps[i+1] = acc
    out = []
    o = L
    while o + WIN <= N:
        W = WIN - L
        if W < MINW:
            break
        den = (ps[o+WIN] - ps[o]) / W
        if den >= thr:
            # extend
            a = o
            while a > L:
                W2 = WIN - L
                d2 = (ps[a-1+WIN] - ps[a-1]) / W2
                if d2 >= thr:
                    a -= 1
                else:
                    break
            b = o + WIN
            while b + WIN <= N:
                d2 = (ps[b+WIN] - ps[b]) / (WIN - L)
                if d2 >= thr:
                    b += WIN
                else:
                    break
            out.append((a, b, den))
            o = b
        else:
            o += 8
    return out

allres = []
for L in range(4, 49):
    for (a, b, d) in runs_of_high(L, 0.60):
        allres.append((b-a, a, b, L, d))

allres.sort(key=lambda x: -x[0])
print('=== 周期结构区间（按长度降序，取前 60）===')
for ln, a, b, L, d in allres[:60]:
    print(' prg 0x%05X-0x%05X file 0x%05X-0x%05X bank%02d bank_off 0x%04X  len=%dB stride=%d den=%.2f' % (
        a, b-1, 0x10+a, 0x10+b-1, a//0x4000, a%0x4000, ln, L, d))