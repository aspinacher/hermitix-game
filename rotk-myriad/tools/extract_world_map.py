# -*- coding: utf-8 -*-
# 世界地图数据提取 v2 —— 按 CL-222 字节级定案修正：
#   块 = bank*0x2000 + 72*block_index（72B = 64 tile 索引 + 8 属性字节，每列 1 字节）
#   块内单位（16x16）列主序：unit = 8*col + row
#   属性 bit(7-行) 选主表(+0x400)/备用(+0x000)
#   组 = (列<80 ? 0 : 7)（ROM 规则 $D944 实证）
#   记录 4 字节 = TL,BL,TR,BR（CL-222 定案；象限位摆放 q=2*row+col 在渲染侧处理）
# 注意：CHR 地形源 = PRG 0x20080（bank$10，tileValue 0x80+）——tile 表记录的象限号与
#       0x80+ 域的对应（$F9A0 链）尚未闭合（登记硬前置），本版只交数据层。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
NCOL, NROW = 128, 32
GRID_BASE = 0x32 * 0x2000 + 0x1000        # 0x65000
DA50 = [0x80, 0x8D, 0x9A, 0xA7] * 4
DA60 = [0x1E]*4 + [0x20]*4 + [0x22]*4 + [0x24]*4

def tile_rec(group, ti, main):
    bank = DA60[group]
    cpu = DA50[group] * 0x100 + ti * 4 + (0x400 if main else 0)
    off = bank * 0x2000 + (cpu - 0x8000)
    return list(prg[off:off + 4])

grid = []
for D in range(NCOL):
    for F in range(NROW):
        off = GRID_BASE + D * 64 + F * 2
        grid.append((D, F, prg[off], prg[off + 1]))

blocks = {}
def get_block(tb, bi):
    key = (tb, bi)
    if key not in blocks:
        boff = tb * 0x2000 + bi * 72
        blocks[key] = prg[boff:boff + 72]
    return blocks[key]

tileset = {}
layout = []
attrs = []
for D, F, bi, tb in grid:
    group = 0 if D < 80 else 7
    blk = get_block(tb, bi)
    cell = []
    cell_attrs = []
    for uc in range(64):          # 列主序：unit = 8*col + row
        uc_col, uc_row = uc // 8, uc % 8
        ti = blk[uc]
        attr_byte = blk[0x40 + uc_col]
        main = (attr_byte >> (7 - uc_row)) & 1
        rec = tile_rec(group, ti, main)
        key = str(rec)
        if key not in tileset:
            tileset[key] = {"id": len(tileset), "tiles": rec, "quad_order": "TL,BL,TR,BR"}
        cell.append(tileset[key]["id"])
        cell_attrs.append(attr_byte)
    layout.append(cell)
    attrs.append(cell_attrs)

used_tiles = sorted(tileset.values(), key=lambda t: t["id"])
out = {
    "_meta": {
        "source": "本项目 ROM 自行导出 v2（CL-222 字节级定案：块步长 72/列主序/属性按列/记录 TL,BL,TR,BR）",
        "grid": "128 列 x 32 行，格 2B=(block_index,tile_bank)；块 72B=64 tile 索引(列主序)+8 属性字节(每列 1B,bit7-行选表)",
        "group": "组=(列<80?0:7)（ROM $D944 规则）；tile 表 CPU=$DA50[组]*$100+ti*4+(主表?+$400:0)，bank=$DA60[组]",
        "chr_blocker": "象限 CHR 号→NT tile 字节映射未闭合（$F9A0 链静态重放为登记硬前置）；地形 CHR 源已定案=PRG 0x20080(bank$10, tileValue 0x80+)",
        "v1_errors": "v1(0152fa7) 三错：块步长 64(应72)/属性 64B(应8B列式)/单位行主序(应列主序)；CHR 源误用 0x37200(标题字库)",
        "extracted": "2026-12-11"
    },
    "dims": {"cols": NCOL, "rows": NROW, "cell_units": 64, "unit_px": 16},
    "tileset": [{"id": t["id"], "tiles": t["tiles"], "quad_order": t["quad_order"]} for t in used_tiles],
    "layout": layout,
    "attrs": attrs
}
json.dump(out, open(os.path.join(ROOT, "extracted", "world_map_data.json"), "w", encoding="utf-8"), ensure_ascii=False)
print("cells:", len(layout), " unique tile records:", len(used_tiles))
