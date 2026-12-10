# -*- coding: utf-8 -*-
"""验证简体 ROM 字库排列是否与 char_list.txt 映射一致
11x11 字，每字 16 字节，逐位连续打包（bit_idx = x + y*11，LSB first）
渲染为 ASCII art 供人工核对字形
"""
import os
ROM = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "tmp", "吞食天地2 诸葛孔明传复刻版.nes"))
data = open(ROM, "rb").read()

def unpack_11x11(font_off):
    """返回 11x11 的位图（True=实心），逐位连续打包 LSB first"""
    bits = []
    for i in range(16):
        b = data[font_off + i]
        for k in range(8):
            bits.append((b >> k) & 1)
    grid = [[False]*11 for _ in range(11)]
    for bit_idx in range(121):
        x = bit_idx % 11
        y = bit_idx // 11
        if bits[bit_idx]:
            grid[y][x] = True
    return grid

def art(grid):
    return "\n".join("".join("██" if c else "  " for c in row) for row in grid)

# char_list.txt 里的字库起点与汉字
# 90910 = 劍斧槍弓刀平山森水心返其（11 字）
print("=== 字库 @0x90910 前几个字（应为 劍斧槍弓刀平山森水心返其 或简体对应）===")
hanzi_90910 = "劍斧槍弓刀平山森水心返其"
for i, ch in enumerate(hanzi_90910[:4]):
    grid = unpack_11x11(0x90910 + i*16)
    print(f"\n--- [{ch}] @0x{0x90910+i*16:X} ---")
    print(art(grid))

# 90A10 = 劉備關羽張飛孔趙雲馬超黃忠明諸葛（15 字）
print("\n\n=== 字库 @0x90A10 前几个字（应为 劉備關羽張飛 或简体）===")
hanzi_90A10 = "劉備關羽張飛孔趙雲馬超黃忠明諸葛"
for i, ch in enumerate(hanzi_90A10[:4]):
    grid = unpack_11x11(0x90A10 + i*16)
    print(f"\n--- [{ch}] @0x{0x90A10+i*16:X} ---")
    print(art(grid))
