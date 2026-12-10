# -*- coding: utf-8 -*-
"""验证简体 ROM 字库字形与 char_list 映射的一致性
关键：渲染特定索引字形，判断是简体还是繁体、映射是否错位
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

# 关键索引验证
tests = [
    (0x1A9, "char_list 说它是: "),   # 解码出来是"容"，应为"客"
    (0x191, ""),                     # 解码出来是"店"
    (0x1AA, ""),                     # 
    (0x17C, ""),
]
print("=== 验证简体 ROM 字库索引字形 ===")
for idx, _ in tests:
    off = 0x90010 + idx*16
    g = unpack_11x11(off)
    label = idx2char.get(idx, "<未映射>")
    print(f"\n--- idx {idx:#x} (char_list 映射为 '{label}') 文件偏移 0x{off:X} ---")
    print(art(g))

# 对比：渲染 char_list 里明确是"客"和"容"的索引，看字形差异
print("\n\n=== 在 char_list 里找 '客' 和 '容' 的索引 ===")
for ch in "客容店":
    found = [i for i,c in idx2char.items() if c==ch]
    print(f"  '{ch}' -> idx {[hex(x) for x in found]}")
