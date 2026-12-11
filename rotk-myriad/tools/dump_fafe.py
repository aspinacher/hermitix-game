# -*- coding: utf-8 -*-
# 提取 $FAFE 映射表（固定 bank file offset $3AFE，256+ 条目）：
#   NT tile 字节 = bank_fixed[$3AFE + tile_index*4 + quadrant]
# 并与 tile 表记录（象限 CHR 号）对照，验证假设「象限值 q → 源 tile q → NT 0x80+q」。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bank = open(os.path.join(ROOT, "rotk-myriad", "extracted", "bank_fixed_c000.bin"), "rb").read()
FAFE = 0x3AFE
table = list(bank[FAFE:FAFE + 256])
print("FAFE[0:32]:", " ".join("%02X" % b for b in table[:32]))
print("FAFE[32:64]:", " ".join("%02X" % b for b in table[32:64]))
print("values >=0x80:", sum(1 for b in table if b >= 0x80), "/256")

# 与 world_map_data.json 的 tile 记录对照：rec[t] 象限值 vs FAFE[ti*4+q]
d = json.load(open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8"))
ts = d["tileset"]
print()
print("=== tile 记录 → FAFE 映射抽样（前 12 条）===")
for t in ts[:12]:
    ti = None
    # ti 未知（记录里没有 ti）——用记录的 4 个象限值反查：FAFE[ti*4+q] 应与其构成对应
    print(t["id"], "tiles:", t["tiles"])
# 反向：对每条记录，穷举 ti 使 FAFE[ti*4+0..3] 与 rec 有对应关系
# 先看 FAFE 表本身 256 项的结构
print()
print("=== FAFE 表按 4 分组视图（ti*4+q）===")
for ti in range(0, 16):
    row = [table[ti*4 + q] for q in range(4)]
    print("ti %2d:" % ti, " ".join("%02X" % b for b in row))
