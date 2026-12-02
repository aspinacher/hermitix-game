# -*- coding: utf-8 -*-
"""gen_palace_tiles.py — 宫殿修复新增瓦片贴图生成器（CL-36，决策方案A/CB/房舍同批落地）。

产出（rotk-myriad/data/assets/tiles/，60x60 原生，横向无缝可平铺；色码全部取自
data/assets/palette.json —— 全绘制色唯一事实源，零硬编码 RGB）：

御座四切片族（方案A：引擎 rows6-9 cols14-15 平铺 = 120x240 一座连续御座，与 FC 御座 2x4 格同构）：
  throneTop.png   行6：华盖顶帘(黑框+白铃)+白饰沿+靠背顶段(双樽柱)
  throneBack.png  行7：靠背中段(中轴淡紫纹+横饰分段+樽柱延续)
  throneSeat.png  行8：扶手(黑沿+淡紫雕块)+座面上沿
  throneBase.png  行9：座面+基座+四足(白足周期30)
  色系 = FC h033 属性表实证 g3=[0F,20,23,13]（黑/白/淡紫/紫），结构对齐 ref_fc_throne_block.png

CB 条纹毯（rows12-15 cols12-17，blocked=false 可走织物）：
  stripeCarpet.png  FC tile 0xCB CHR 实证图案 [v3暗红x3, v2金x1, v3暗红x3, v0黑x1]，
                    节律 8 FCpx/周期；引擎格 60px=16FCpx=2 周期 -> 每格 2 道金纹+2 道黑线。
                    象限调色板实证 [0F,37,27,16]。

房舍横带（城图 xuzhou.json 建筑，blocked=true）：
  house.png   瓦檐(暗红+瓦楞)+白墙木构+门面(门+窗)+台基，横向无缝周期60；
               城图无 FC 实证档案（引擎原创设计），按项目既有横带设计语言(B 华带式)原创。

同时输出现场合成预览到 .workbuddy/tools/out/cl35_map/prod_*.png 供肉眼验收。
"""
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
GAME = HERE.parent.parent / "rotk-myriad"
TILES_DIR = GAME / "assets" / "tiles"
PALETTE = GAME / "data" / "assets" / "palette.json"
OUT = HERE / "out" / "cl35_map"
SIZE = 60


def load_palette() -> list:
    import json
    raw = json.loads(PALETTE.read_text(encoding="utf-8"))["raw"]
    return [tuple(c) for c in raw]


def draw(t, rects):
    """rects: [(x0,y0,x1,y1,color)] 便捷绘制。"""
    d = ImageDraw.Draw(t)
    for x0, y0, x1, y1, c in rects:
        d.rectangle([x0, y0, x1, y1], fill=c)
    return t


def tile(pal):
    return Image.new("RGB", (SIZE, SIZE), pal[0x13])  # 紫底（御座族默认）


# ---------------------------------------------------------------- 御座四切片（g3 紫系）
def throne_top(pal):
    """行6：华盖顶帘 + 靠背顶段。黑框/白铃垂苏/白饰沿/淡紫线/紫靠背+双白樽柱。"""
    t = tile(pal)
    r = [
        (0, 0, 59, 2, pal[0x0F]),                       # 顶框
    ]
    for x in range(3, SIZE, 10):                        # 华盖垂铃（黑底白点，周期10无缝）
        r.append((x, 3, x + 5, 9, pal[0x0F]))
        r.append((x + 1, 4, x + 2, 8, pal[0x20]))
    r += [
        (0, 10, 59, 12, pal[0x20]),                     # 华盖下沿白饰
        (0, 13, 59, 14, pal[0x23]),                     # 淡紫线
        (0, 24, 59, 25, pal[0x23]),                     # 靠背横饰（先画线后被柱压）
        (0, 44, 59, 45, pal[0x23]),
        (2, 15, 9, 57, pal[0x20]),                      # 左樽柱
        (32, 15, 39, 57, pal[0x20]),                    # 右樽柱（周期60：两列平铺得四柱等距）
    ]
    return draw(t, r)


def throne_back(pal):
    """行7：靠背中段。樽柱延续上段+中轴淡紫纹+黑/淡紫横饰分段。"""
    t = tile(pal)
    r = [
        (0, 0, 59, 1, pal[0x23]),                       # 接缝淡紫线
        (20, 6, 24, 40, pal[0x23]),                     # 中轴淡紫纹
        (0, 18, 59, 19, pal[0x0F]),                     # 黑横饰
        (0, 30, 59, 31, pal[0x23]),                     # 淡紫横饰
        (0, 44, 59, 45, pal[0x0F]),
        (2, 0, 9, 40, pal[0x20]),                       # 左樽柱延续
        (32, 0, 39, 40, pal[0x20]),                     # 右樽柱延续
        (0, 58, 59, 59, pal[0x23]),                     # 底沿
    ]
    return draw(t, r)


def throne_seat(pal):
    """行8：扶手 + 座面上沿。黑扶手沿/淡紫雕块/黑座沿。"""
    t = tile(pal)
    r = [
        (0, 0, 59, 4, pal[0x0F]),                       # 扶手沿
        (0, 5, 59, 8, pal[0x23]),
    ]
    for x in (0, 20, 40):                               # 扶手雕块（淡紫黑框，周期20无缝）
        r.append((x, 10, x + 15, 36, pal[0x23]))
        r.append((x, 10, x + 15, 11, pal[0x0F]))
        r.append((x, 35, x + 15, 36, pal[0x0F]))
    r += [
        (0, 38, 59, 41, pal[0x0F]),                     # 座面沿
        (0, 42, 59, 45, pal[0x23]),
        (0, 58, 59, 59, pal[0x23]),
    ]
    return draw(t, r)


def throne_base(pal):
    """行9：座面 + 基座 + 四足。白足黑顶（周期30：两列平铺得四足）。"""
    t = tile(pal)
    r = [
        (0, 0, 59, 1, pal[0x23]),                       # 接缝
        (0, 20, 59, 22, pal[0x0F]),                     # 基座沿
        (0, 23, 59, 26, pal[0x23]),
    ]
    for x in (4, 34):
        r.append((x, 30, x + 6, 55, pal[0x20]))         # 足
        r.append((x, 30, x + 6, 31, pal[0x0F]))
    r.append((0, 56, 59, 59, pal[0x0F]))                # 底沿
    return draw(t, r)


# ---------------------------------------------------------------- CB 条纹毯（FC CHR 实证）
def stripe_carpet(pal):
    """FC tile 0xCB：暗红底 + 金横纹 + 黑细线，周期 8 FCpx；60px 格 = 2 周期。"""
    t = Image.new("RGB", (SIZE, SIZE), pal[0x16])       # 暗红底
    r = [
        (0, 11, 59, 14, pal[0x27]),                     # 金横纹 1
        (0, 26, 59, 29, pal[0x0F]),                     # 黑细线 1
        (0, 41, 59, 44, pal[0x27]),                     # 金横纹 2
        (0, 56, 59, 59, pal[0x0F]),                     # 黑细线 2（与下一格接续）
    ]
    return draw(t, r)


# ---------------------------------------------------------------- 房舍横带（城图建筑）
def house(pal):
    """瓦檐 + 白墙木构 + 门面（门+窗）+ 台基，横向无缝周期60。"""
    t = Image.new("RGB", (SIZE, SIZE), pal[0x20])       # 白墙
    r = [
        (0, 0, 59, 2, pal[0x0F]),                       # 檐口
    ]
    for x in range(0, SIZE, 10):                        # 瓦顶（暗红+黑瓦楞，周期10）
        r.append((x, 3, x + 8, 9, pal[0x16]))
        r.append((x, 3, x + 1, 9, pal[0x0F]))
    r += [
        (0, 10, 59, 12, pal[0x0F]),                     # 檐下影
        (0, 13, 59, 15, pal[0x27]),                     # 木楣
        (0, 16, 3, 52, pal[0x27]),                      # 左边框柱
        (56, 16, 59, 52, pal[0x27]),                    # 右边框柱（周期60）
    ]
    for x in (6, 44):                                   # 窗（金框+白棱+黑棂）
        r += [(x, 20, x + 10, 26, pal[0x27]),
              (x + 1, 21, x + 9, 25, pal[0x20]),
              (x + 5, 21, x + 6, 25, pal[0x0F]),
              (x + 1, 23, x + 9, 24, pal[0x0F])]
    r += [                                               # 门（金门框+暗红门板+金钉）
        (22, 26, 37, 52, pal[0x27]),
        (23, 27, 36, 52, pal[0x16]),
        (23, 27, 36, 28, pal[0x0F]),
        (26, 36, 27, 37, pal[0x27]),
        (32, 36, 33, 37, pal[0x27]),
    ]
    r += [
        (0, 53, 59, 55, pal[0x17]),                     # 台基（浅灰石）
        (0, 56, 59, 59, pal[0x0F]),                     # 地沿
    ]
    return draw(t, r)


# ---------------------------------------------------------------- 预览合成
def grid_preview(rows, cols, tiles):
    img = Image.new("RGB", (cols * SIZE, rows * SIZE))
    for i, t in enumerate(tiles):
        img.paste(t, ((i % cols) * SIZE, (i // cols) * SIZE))
    return img


def main() -> int:
    TILES_DIR.mkdir(parents=True, exist_ok=True)
    pal = load_palette()

    throne = [throne_top(pal), throne_back(pal), throne_seat(pal), throne_base(pal)]
    names = ["throneTop.png", "throneBack.png", "throneSeat.png", "throneBase.png"]
    for name, t in zip(names, throne):
        t.save(TILES_DIR / name)

    cb = stripe_carpet(pal)
    cb.save(TILES_DIR / "stripeCarpet.png")

    hs = house(pal)
    hs.save(TILES_DIR / "house.png")

    OUT.mkdir(parents=True, exist_ok=True)
    # 御座族 2列x4行平铺（= 引擎 rows6-9 cols14-15 实际效果）
    b3 = Image.new("RGB", (120, 240))
    for cx in range(2):
        for i, t in enumerate(throne):
            b3.paste(t, (cx * SIZE, i * SIZE))
    b3.resize((300, 600), Image.NEAREST).save(OUT / "prod_throne_block.png")
    # CB 条纹毯 6x4 平铺（= rows12-15 cols12-17 效果）
    grid_preview(4, 6, [cb] * 24).resize((540, 360), Image.NEAREST).save(OUT / "prod_cb_field.png")
    # 房舍横带 8x2 平铺（= 城图最大建筑块效果）
    grid_preview(2, 8, [hs] * 16).resize((480, 120), Image.NEAREST).save(OUT / "prod_house_block.png")

    print("saved tiles ->", TILES_DIR)
    print("saved previews ->", OUT)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())