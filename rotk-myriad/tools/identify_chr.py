# -*- coding: utf-8 -*-
"""自动判别真实 CHR 图块库：
真图块渲染后 4 色相邻同色比例高（>40%），代码数据是随机噪点（~25%）。
同时统计调色板4色使用率。
"""
import os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
data = open(ROM, "rb").read()
prg = data[16:16+655360]

def analyze_bank(bank):
    base = bank*16384
    same_h = 0; total_h = 0; palette = [0]*4; nz = 0
    for t in range(1024):
        b = prg[base+t*16:base+t*16+16]
        if len(b)<16: break
        pix = [0]*64
        for y in range(8):
            lo, hi = b[y], b[y+8]
            for x in range(8):
                bit = 7-x
                pix[y*8+x] = ((lo>>bit)&1) | (((hi>>bit)&1)<<1)
        for y in range(8):
            for x in range(8):
                p = pix[y*8+x]
                palette[p]+=1
                if p: nz+=1
                if x<7:
                    total_h+=1
                    if pix[y*8+x]==pix[y*8+x+1]: same_h+=1
    ratio = same_h/max(total_h,1)
    return ratio, palette, nz

print("=== bank 图形性判别（same_h 越高越像真图块）===")
results=[]
for bank in range(40):
    ratio, pal, nz = analyze_bank(bank)
    results.append((ratio, bank, pal, nz))
for ratio, bank, pal, nz in sorted(results, reverse=True):
    flag = "★图块候选" if ratio>0.42 else ("可能图块" if ratio>0.35 else "")
    print(f"bank {bank:2d}: 相邻同色={ratio:.3f} 非零像素={nz:5d}/65536 调色板={pal} {flag}")
