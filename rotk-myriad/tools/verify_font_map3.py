# -*- coding: utf-8 -*-
"""关键验证：这个"复刻版"的字库排序 vs champyen 繁体字库是否一致
方法：渲染关键索引字形，人工比对；并搜索特定词的实际编码
"""
import os, re
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
CHARLIST = os.path.join(ROOT, "reference", "char_list.txt")
data = open(ROM, "rb").read()

def unpack_11x11(font_off):
    bits = []
    for i in range(16):
        b = data[font_off + i]
        for k in range(8):
            bits.append((b >> k) & 1)
    grid = [[False]*11 for _ in range(11)]
    for bi in range(121):
        grid[bi//11][bi%11] = bool(bits[bi])
    return grid

def art(grid):
    return "\n".join("".join("██" if c else "  " for c in row) for row in grid)

# 解析 char_list 映射
idx2char = {}
lines = open(CHARLIST, encoding="utf-8").read().splitlines()
i = 0
while i < len(lines):
    m = re.match(r"([0-9A-Fa-f]+),([0-9A-Fa-f]+)", lines[i].strip())
    if m:
        off = int(m.group(1),16); cnt = int(m.group(2),16)
        hanzi = lines[i+1] if i+1 < len(lines) else ""
        idx0 = (off-0x90010)//16
        for k,ch in enumerate(hanzi):
            if k<cnt: idx2char[idx0+k]=ch
        i += 2
    else:
        i += 1

# 渲染 "客" 在 char_list 的索引 0x690，看简体 ROM 此位置是什么字形
print("=== char_list 中 '客'=0x690, '容'=0x1a9, '纳'='納' ===")
for ch in ["客","容","剑","劍","纳","納"]:
    idxs = [x for x,c in idx2char.items() if c==ch]
    print(f"  char_list '{ch}' -> {[hex(x) for x in idxs]}")

print("\n=== 简体 ROM 字库中这几个索引的实际字形 ===")
for idx in [0x690, 0x1a9]:
    g = unpack_11x11(0x90010 + idx*16)
    print(f"\n--- ROM idx {idx:#x}（文件 0x{0x90010+idx*16:X}），char_list 说='{idx2char.get(idx,'?')}' ---")
    print(art(g))

# 关键：找"客"字。如果字库重排了，需要重新建映射。
# 扫描字库，找字形 = 宝盖头(宀) + 各（夂+口）的字
# 简化：先看 char_list 里"客"=0x690 在 ROM 是什么
print("\n\n=== 直接判断：ROM 里 idx 0x690 是不是'客' ===")
g = unpack_11x11(0x90010 + 0x690*16)
print(art(g))
