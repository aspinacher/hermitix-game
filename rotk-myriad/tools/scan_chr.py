# -*- coding: utf-8 -*-
"""扫描 ROM 中的 CHR 图块数据（NES 2bpp 8x8 tile，每 tile 16 字节）
CHR-RAM 游戏的图块在 PRG 里压缩/明文存储，运行时 DMA 到 PPU。
方法：
1. 对每个 16KB bank，按 16 字节切 tile，计算"有效 tile"占比
   有效 tile = 至少有若干非零字节，且高低 bitplane 组合合理
2. 渲染候选连续图块区为 PNG（8x8 tile 网格）供识别
"""
import os
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
OUT = os.path.join(ROOT, "extracted")
data = open(ROM, "rb").read()
prg = data[16:16+655360]

def tile_validity(prg, off):
    """判断 off 处 16 字节是否像一个有效 2bpp tile。
    返回 (score, nonzero_bytes)"""
    b = prg[off:off+16]
    if len(b) < 16: return (0, 0)
    nz = sum(1 for x in b if x != 0)
    if nz == 0: return (0, 0)
    # 2bpp: 前8字节是低平面，后8字节是高平面。有效tile两平面都有数据
    low = sum(1 for x in b[0:8] if x)
    high = sum(1 for x in b[8:16] if x)
    return (min(low, high), nz)

def render_tiles(prg, start, count, cols, path, scale=1):
    """渲染连续 tile 为 PNG"""
    tw, th = 8, 8
    rows = (count + cols - 1)//cols
    img = Image.new("L", (cols*tw*scale, rows*th*scale), 0)
    for t in range(count):
        off = start + t*16
        b = prg[off:off+16]
        if len(b) < 16: break
        for y in range(8):
            lo, hi = b[y], b[y+8]
            for x in range(8):
                bit = 7-x
                pix = ((lo>>bit)&1) | (((hi>>bit)&1)<<1)
                # 0=透明(黑), 1/2/3 = 不同灰度
                val = [0, 85, 170, 255][pix]
                px = (t%cols)*tw + x
                py = (t//cols)*th + y
                for dy in range(scale):
                    for dx in range(scale):
                        img.putpixel((px*scale+dx, py*scale+dy), val)
    img.save(path)
    return path

# 扫描每个 bank 的"连续有效 tile 段"
print("=== 各 bank 有效 tile 段扫描 ===")
for bank in range(40):
    base = bank*16384
    runs = []
    cur_start = -1; cur_len = 0
    for t in range(1024):
        off = base + t*16
        score, nz = tile_validity(prg, off)
        # 有效 tile: 两平面都有数据(score>=2)，或至少非零
        if score >= 2:
            if cur_start < 0: cur_start = t
            cur_len += 1
        else:
            if cur_len >= 32:  # 连续 32 个 tile 以上才算候选图块区
                runs.append((cur_start, cur_len))
            cur_start = -1; cur_len = 0
    if cur_len >= 32:
        runs.append((cur_start, cur_len))
    if runs:
        runs_sorted = sorted(runs, key=lambda r:-r[1])[:5]
        print(f"bank {bank:2d}: " + ", ".join(f"tile[{s}-{s+l}] len={l}" for s,l in runs_sorted))

# 重点渲染几个候选区（bank 9 全段、bank 6）
print("\n=== 渲染候选图块区 ===")
# bank 9 从 0 开始
render_tiles(prg, 9*16384, 1024, 32, os.path.join(OUT,"chr_bank09.png"), scale=2)
print("  chr_bank09.png (bank9 全 1024 tile)")
render_tiles(prg, 6*16384, 1024, 32, os.path.join(OUT,"chr_bank06.png"), scale=2)
print("  chr_bank06.png (bank6 全 1024 tile)")
print("done")
