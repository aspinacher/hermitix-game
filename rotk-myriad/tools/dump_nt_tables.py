# -*- coding: utf-8 -*-
# Dump 固定 bank 相关表：$FAEE(组页表16)、$FAFE(NT映射256+)、$FACA 区域、$0360 相关上下文。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bank = open(os.path.join(ROOT, "rotk-myriad", "extracted", "bank_fixed_c000.bin"), "rb").read()
def at(cpu, n):
    off = cpu - 0xC000
    return list(bank[off:off + n])
print("=== FAEE 组页表 (16) ===")
print(" ".join("%02X" % b for b in at(0xFAEE, 16)))
print("=== FAFE NT 映射 (256) ===")
t = at(0xFAFE, 256)
for i in range(0, 256, 16):
    print("ti %3d:" % (i // 4), " ".join("%02X" % b for b in t[i:i+16]))
print("=== FACA 区域 (16) ===")
print(" ".join("%02X" % b for b in at(0xFACA, 16)))
out = {
    "faee_group_pages": at(0xFAEE, 16),
    "fafe_nt_map_256": t,
    "faca_region_16": at(0xFACA, 16),
    "note": "NT tile 字节 = FAFE[tile_index*4 + quadrant]（$F9CF 实证）；组页表 FAEE[group]=$05 块数据页"
}
json.dump(out, open(os.path.join(ROOT, "rotk-myriad", "extracted", "nt_map_tables.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved nt_map_tables.json")
