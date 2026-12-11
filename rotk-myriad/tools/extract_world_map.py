# -*- coding: utf-8 -*-
# 世界地图数据提取（ROM 自行导出）——按旧取证 map_decode2/worldmap_render 已实证的格式。
# 产出：extracted/world_map_data.json（网格布局+瓦片集 CHR 字节+属性），PNG 渲染交子智能体。只读 ROM。
import os, json
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
NCOL, NROW = 128, 32
GRID_BASE = 0x32 * 0x2000 + 0x1000        # 0x65000
CHR_BASE = 0x37200                        # 世界地图 CHR 图案（未压缩 8KB）
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x1E, 0x1E, 0x1E, 0x20, 0x20, 0x20, 0x20, 0x22, 0x22, 0x22, 0x22, 0x24, 0x24, 0x24, 0x24]

def tile_rec(g, idx, alt):
    base = DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + (0 if alt else 0x300) + idx * 4
    return list(prg[base:base + 4])

def chr16(t):
    return list(prg[CHR_BASE + t * 16: CHR_BASE + t * 16 + 16])

grid = []
for D in range(NCOL):
    for F in range(NROW):
        off = GRID_BASE + D * 64 + F * 2
        grid.append((D, F, prg[off], prg[off + 1]))

blocks = {}
def get_block(tb, bi):
    key = (tb, bi)
    if key not in blocks:
        boff = tb * 0x2000 + bi * 64
        blocks[key] = prg[boff:boff + 128]
    return blocks[key]

tileset = {}
layout = []
attrs = []
for D, F, bi, tb in grid:
    g = 0 if D < 80 else 7   # 徐州/淮南区域实证组；全图组映射($1D)为开放题（REA 待办）
    blk = get_block(tb, bi)
    cell = []
    cell_attrs = []
    for ty in range(8):
        row = []
        arow = []
        for tx in range(8):
            ti = blk[ty * 8 + tx]
            attr = blk[64 + ty * 8 + tx]
            alt = 1 if attr else 0
            rec = tile_rec(g, ti, alt)
            key = str(rec)   # 瓦片身份=4 象限 CHR 号；attr 进布局层（调色板/变体用）
            if key not in tileset:
                tileset[key] = {"id": len(tileset), "tiles": rec,
                                "chr": [chr16(t) for t in rec]}
            row.append(tileset[key]["id"])
            arow.append(attr)
        cell.append(row)
        cell_attrs.append(arow)
    layout.append(cell)
    attrs.append(cell_attrs)

used_tiles = sorted(tileset.values(), key=lambda t: t["id"])
out = {
    "_meta": {
        "source": "本项目 ROM 自行导出（格式实证：旧取证 map_decode2，ROM $D8F0-$DA20 反汇编链）",
        "grid": "128 列 x 32 行，格=128B 块（64 tile 索引+64 属性），tile 表 4 字节=TL/BL/TR/BR 象限 CHR 号",
        "chr": "CHR 图案 @prg 0x37200（未压缩），每 tile 16 字节 2bpp",
        "cell_px": "每格 128x128 px（8x8 个 16x16 瓦片），全图 16384x4096 px",
        "group_note": "组 $1D 全图映射为开放题；本提取用 g=0(D<80)/g=7(D>=80)（徐州区域实证组合）",
        "extracted": "2026-12-11"
    },
    "dims": {"cols": NCOL, "rows": NROW, "cell_tiles": 8, "tile_px": 16},
    "tileset": [{"id": t["id"], "tiles": t["tiles"], "chr": t["chr"]} for t in used_tiles],
    "layout": layout,
    "attrs": attrs
}
json.dump(out, open(os.path.join(ROOT, "extracted", "world_map_data.json"), "w", encoding="utf-8"), ensure_ascii=False)
print("cells:", len(layout), " unique tiles:", len(used_tiles))
