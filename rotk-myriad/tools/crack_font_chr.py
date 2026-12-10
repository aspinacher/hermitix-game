# -*- coding: utf-8 -*-
"""破解字库精确结构与图块(CHR)数据位置
关键问题：
A. 字库 @0x90010：每个字符是 16 字节（8x16）还是 32 字节（8x16 双色/16x16）？
B. 中文前缀 E0-EF 实际用了哪几段？索引范围？
C. 图块数据（CHR-RAM 解压目标，8x8 tile，每 tile 16 字节）在 PRG 何处？
"""
import os
from collections import Counter

ROM = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "tmp", "吞食天地2 诸葛孔明传复刻版.nes"))
OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "extracted"))
data = open(ROM, "rb").read()
prg = data[16:16+655360]

# ---- A. 字库 tile 尺寸验证 ----
# 观察：0x90010 处 "3C 42 42 42 42 42 42 3C 00..." = 字符'0'的 8x8 上部
# 之后还有 8 字节 0，说明是 8x16（高16行），每字符 16 字节
# 验证：连续 16 字节为一组，看第 8 字节之后是否还有有效数据
print("=== A. 字库 0x90010 前 64 字节（4 个字符，若 16 字节/字）===")
for ch in range(4):
    off = 0x90010 + ch*16
    print(f"  字{ch} @{off:06X}: " + " ".join(f"{prg[off+k]:02X}" for k in range(16)))

# 检查是否有 8x8 布局（每字符 8 字节，相邻字距 8）
print("\n=== 若 8x8 布局（8 字节/字），前 16 字节 ===")
print("  " + " ".join(f"{prg[0x90010+k]:02X}" for k in range(16)))

# ---- B. 中文前缀使用统计 ----
print("\n=== B. 文本段中的前缀字节分布 ===")
SEGMENTS = [("msg1",0x54410,0x56C10),("msg2",0x58410,0x592D8),("msg3",0x5C410,0x5D51B),
            ("msg4",0x60410,0x61BF6),("msg5",0x80410,0x81185),("msg6",0x84410,0x86E1B),
            ("msg7",0x88410,0x8A0D5),("msg8",0x8C410,0x8D779)]
pref = Counter()
for _,s,e in SEGMENTS:
    i = s
    while i < e:
        b = prg[i]
        if 0xE0 <= b <= 0xEF:
            pref[b] += 1
            i += 2
        elif b == 0x00:
            break
        else:
            i += 1
print("  前缀分布:", dict(sorted(pref.items())))
total = sum(pref.values())
print(f"  双字节汉字总数: {total}")

# 索引范围（按 (prefix-0xE0)<<8 | low）
max_idx = 0; min_idx = 0xFFFF
for _,s,e in SEGMENTS:
    i = s
    while i < e:
        b = prg[i]
        if 0xE0 <= b <= 0xEF:
            idx = ((b-0xE0)<<8) | prg[i+1]
            max_idx = max(max_idx, idx); min_idx = min(min_idx, idx)
            i += 2
        elif b == 0:
            break
        else:
            i += 1
print(f"  字库索引范围: {min_idx} ({min_idx:#x}) ~ {max_idx} ({max_idx:#x})")

# ---- C. 图块数据定位：找 8x8 tile 特征 ----
# NES tile = 16 字节（每字节一行 8 像素，2 bitplane）。图块数据通常是重复的低熵模式。
# 扫描每个 16KB bank 的"tile 密度"：按 16 字节对齐切块，统计不同块值（tile 通常 <256 种）
print("\n=== C. 各 bank 的 tile 相似度扫描（16B 块）===")
def tile_entropy_probe(prg, bank_idx):
    base = bank_idx*16384
    # 统计 16 字节块的去重数（块值模式）
    seen = set()
    for off in range(0, 16384, 16):
        seen.add(bytes(prg[base+off:base+off+16]))
    return len(seen)

# 重点看熵较低的 bank（5,6,7,9,13,18,19,25,31）
for b in [5,6,7,9,13,18,19,25,31]:
    n = tile_entropy_probe(prg, b)
    print(f"  bank {b:2d}: 16B 块去重数 = {n} (1024 对齐块)")

# 找 CHR 特征：NES CHR bank 常见特征是有大量重复 00 块和纹理块
print("\n=== bank 内容首字节特征（判断代码 vs 数据）===")
for b in [5,6,7,9,25,31]:
    base = b*16384
    head = " ".join(f"{prg[base+k]:02X}" for k in range(16))
    print(f"  bank {b:2d} head: {head}")

print("\ndone")
