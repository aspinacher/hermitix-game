#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""只读扫描：定长记录「阶梯列」检测。
度量：记录长度 L、列 f 上，连续 W 条记录的该列单调不减（或恒定）的比例。
对 RPG 数值表（等级/HP/EXP/索引列）这是强特征。
复杂度 O(N) per L，用前缀和。"""
import sys, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw = open(romcfg.resolve_rom('original'),'rb').read()
prg = raw[0x10:]
N = len(prg)
MINR = 12          # 最少记录数

def scan(LO, HI, Ls, minfrac=0.90, minlen=None):
    out = []
    for L in Ls:
        R = (HI-LO)//L
        if R < MINR:
            continue
        # nondec indicator over the column sequence, per residue f
        # seq positions: base+f, base+f+L, ...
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
            # sliding windows of W records
            for W in (MINR, 16, 24, 32, 48, 64):
                if W > m:
                    continue
                den = pnd[m]-pnd[m-W]
                eqn = peq[m]-peq[m-W]
                if (W-1) and den >= minfrac*(W-1):
                    # only report if not fully constant (that'd be padding)
                    if eqn < (W-1)*0.98:
                        out.append((W, LO+f, L, f, den, eqn, m))
    return out

res = scan(0, N, [4,6,8,10,12,16,20,24,32])
# 去重：同一 (L,f) 不同 W 只保留最长
best = {}
for W, a, L, f, den, eqn, m in res:
    k = (L, f, a)
    if k not in best or W > best[k][0]:
        best[k] = (W, den, eqn, m)
rows = sorted(best.items(), key=lambda kv: -kv[1][0])
print('=== 阶梯列候选（W 降序）前 80 ===')
print(' L  f  W  记录起(file)  bank/boff      nd  eq')
for (L, f, a), (W, den, eqn, m) in rows[:80]:
    print(' %2d %2d %3d  0x%05X  bank%02d/%04X  %.2f %.2f' % (
        L, f, W, 0x10+a, a//0x4000, a%0x4000, den/max(1,W-1), eqn/max(1,W-1)))