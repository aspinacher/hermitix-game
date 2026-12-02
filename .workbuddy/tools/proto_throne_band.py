# -*- coding: utf-8 -*-
"""proto_throne_band.py — 御座贴图方案原型（决策支持用预览，非交付资产）。

产出（out/cl35_map/）：
  ref_fc_throne_block.png   FC 御座实证原图（NT rows8-11 cols14-15，32x64 -> 120x240 NEAREST 放大）= 结构基准
  ref_fc_throne_s1..s4.png  同上四行切片（与方案A切片同源结构）

  方案A（四行切片族，FC g3 紫系）：
  proto_throne_s1..s4.png   4 个 60x60 切片（华盖+靠背顶 / 靠背中段 / 扶手+座 / 基座+足），各自横向无缝
  proto_opt3_block.png      平铺效果：2 列 x 4 行（= 引擎 rows6-9 cols14-15，与 FC 御座 2x4 格同比例）-> 一座连续御座

  方案B（双字符紧凑御座，FC g3 紫系）：
  proto_throne_top.png      上幅（华盖+靠背）
  proto_throne_bot.png      下幅（座面+基座+足）
  proto_opt2_block.png      平铺效果：2 列 x 2 行（= 引擎 rows6-7 cols14-15）-> 紧凑御座（120x120，比例压扁）

  方案C（单字符回归 CL-28 原设计语言，金/暗红）：
  proto_throne_band.png     CL-28 横向连续带纹单字符（华盖线+红绒靠背+金足）
  proto_opt1_block.png      平铺效果：2 列 x 4 行 -> 连续带纹（重复带感，非一座御座）

  FC CB 条纹毯（rows12-15 前毯候选，红地金）：
  proto_cb_carpet.png       单幅（红地+金横纹+黑底沿）
  proto_opt_cb_field.png    6x4 平铺效果

色码取自 cl35_region_render.REF_PAL（NES 2C02 64 色）。FC 御座象限调色板组 g3=[0F,20,23,13]
= 黑/白/淡紫/紫（h033 属性表实证）；FC CB 织物 = 暗红(0x16)+金(0x27)+黑(0x0F)。
方案C 保留 CL-28 原有金/暗红设计语言（非 FC g3，作为"既有设计语言回归"对照）。
"""
from pathlib import Path

from PIL import Image, ImageDraw

import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from cl35_region_render import REF_PAL, load_frame_data, render_region

OUT = Path(__file__).resolve().parent / "out" / "cl35_map"

BLACK, PURPLE, LPURPLE, WHITE = REF_PAL[0x0F], REF_PAL[0x13], REF_PAL[0x23], REF_PAL[0x20]
GOLD, DRED = REF_PAL[0x27], REF_PAL[0x16]


# ---------------------------------------------------------------- FC 原图基准
def fc_throne_source() -> Image.Image:
    """FC 御座实证原图：NT rows8-11 cols14-15（2x4 瓦片）以 scale=1 渲染得 32x64 原生像素。"""
    data = load_frame_data()
    return render_region(8, 11, 14, 15, data, "ref", 1, False)


def fc_throne_block() -> Image.Image:
    """32x64 -> 120x240（NEAREST，3.75x）：引擎 rows6-9 cols14-15 的 FC 原图放大版。"""
    return fc_throne_source().resize((120, 240), Image.NEAREST)


def slice_h(t: Image.Image, i: int) -> Image.Image:
    """把 120x240 御座图按行切成第 i 幅 60x60 切片（横向与邻列严格连续）。"""
    return t.crop((0, i * 60, 60, (i + 1) * 60))


# ---------------------------------------------------------------- 方案A：四行切片（FC g3 紫系，手绘引擎语言）
def opt_a_slices():
    """方案A：四行切片族。结构对齐 FC 御座（华盖顶帘/紫靠背分段/扶手座面/基座足），
    色系 = g3 紫/淡紫/白/黑。每幅 60x60 各自横向无缝（内容周期 60），
    2 列 x 4 行平铺 = 一座 120x240 连续御座（与 FC 御座 2x4 格同构同比例）。"""
    s = []
    # slice1 行6：华盖顶帘 + 靠背顶段（白框梃柱 x2-9/x32-39，周期60 保证两列平铺后四柱等距）
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 2], fill=BLACK)            # 顶框
    for x in range(3, 60, 10):                        # 华盖垂铃（黑底白点，周期10无缝）
        d.rectangle([x, 3, x + 5, 9], fill=BLACK)
        d.rectangle([x + 1, 4, x + 2, 8], fill=WHITE)
    d.rectangle([0, 10, 59, 12], fill=WHITE)          # 华盖下沿白饰
    d.rectangle([0, 13, 59, 14], fill=LPURPLE)
    d.rectangle([2, 15, 9, 57], fill=WHITE)           # 靠背樽柱（左）
    d.rectangle([32, 15, 39, 57], fill=WHITE)         # 靠背樽柱（右）
    d.rectangle([2, 24, 39, 25], fill=LPURPLE)        # 靠背横饰（柱间）
    d.rectangle([2, 44, 39, 45], fill=LPURPLE)
    s.append(t)
    # slice2 行7：靠背中段（淡紫心轴/横饰，黑框线）
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 1], fill=LPURPLE)
    d.rectangle([20, 6, 24, 40], fill=LPURPLE)        # 靠背中轴淡紫纹
    d.rectangle([0, 18, 59, 19], fill=BLACK)
    d.rectangle([0, 30, 59, 31], fill=LPURPLE)
    d.rectangle([0, 44, 59, 45], fill=BLACK)
    d.rectangle([0, 58, 59, 59], fill=LPURPLE)
    s.append(t)
    # slice3 行8：扶手 + 座面上沿（黑带扶手/左扶手雕块/座沿）
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 4], fill=BLACK)            # 扶手沿
    d.rectangle([0, 5, 59, 8], fill=LPURPLE)
    for x in (0, 20, 40):                             # 左扶手雕块（淡紫黑框）
        d.rectangle([x, 10, x + 15, 36], fill=LPURPLE)
        d.rectangle([x, 10, x + 15, 11], fill=BLACK)
        d.rectangle([x, 35, x + 15, 36], fill=BLACK)
    d.rectangle([0, 38, 59, 41], fill=BLACK)          # 座面沿
    d.rectangle([0, 42, 59, 45], fill=LPURPLE)
    d.rectangle([0, 58, 59, 59], fill=LPURPLE)
    s.append(t)
    # slice4 行9：座面 + 基座 + 四足（足位周期30 无缝，两列平铺得四足）
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 1], fill=LPURPLE)
    d.rectangle([0, 20, 59, 22], fill=BLACK)          # 基座沿
    d.rectangle([0, 23, 59, 26], fill=LPURPLE)
    for x in (4, 34):                                 # 足（黑顶金...g3 无金：白足黑边）
        d.rectangle([x, 30, x + 6, 55], fill=WHITE)
        d.rectangle([x, 30, x + 6, 31], fill=BLACK)
    d.rectangle([0, 56, 59, 59], fill=BLACK)          # 底沿
    s.append(t)
    return s


# ---------------------------------------------------------------- 方案B：双字符紧凑御座（FC g3 紫系）
def opt_b_top() -> Image.Image:
    """方案B 上幅（华盖+靠背）：60x60 横向无缝，与下幅上下拼接成 120x120 紧凑御座。"""
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 2], fill=BLACK)
    for x in range(3, 60, 10):
        d.rectangle([x, 3, x + 5, 12], fill=BLACK)
        d.rectangle([x + 1, 4, x + 2, 11], fill=WHITE)
    d.rectangle([0, 13, 59, 15], fill=WHITE)
    d.rectangle([0, 16, 59, 17], fill=LPURPLE)
    d.rectangle([20, 20, 24, 44], fill=LPURPLE)       # 靠背中轴淡紫纹
    d.rectangle([0, 34, 59, 35], fill=BLACK)
    d.rectangle([0, 46, 59, 47], fill=LPURPLE)
    d.rectangle([0, 58, 59, 59], fill=BLACK)          # 与下幅接缝
    return t


def opt_b_bot() -> Image.Image:
    """方案B 下幅（座面+基座+足）：横向无缝。"""
    t = Image.new("RGB", (60, 60), PURPLE)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 0, 59, 2], fill=BLACK)            # 接缝
    d.rectangle([0, 3, 59, 6], fill=LPURPLE)
    d.rectangle([0, 8, 59, 10], fill=BLACK)           # 座面沿
    d.rectangle([0, 24, 59, 26], fill=BLACK)          # 基座沿
    d.rectangle([0, 27, 59, 30], fill=LPURPLE)
    for x in (4, 34):
        d.rectangle([x, 34, x + 6, 55], fill=WHITE)
        d.rectangle([x, 34, x + 6, 35], fill=BLACK)
    d.rectangle([0, 56, 59, 59], fill=BLACK)
    return t


# ---------------------------------------------------------------- 方案C：CL-28 单字符带纹（金/暗红设计语言）
def opt_c_band() -> Image.Image:
    """方案C：CL-28「横向连续带纹」——华盖+红绒靠背+金足，全宽横向元素保证水平无缝。
    保留 CL-28 原设计语言（金/暗红，非 FC g3），逐格重复 = 连续宝座凳。"""
    t = Image.new("RGB", (60, 60), GOLD)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 10, 59, 11], fill=BLACK)      # 华盖下沿（全宽连续）
    d.rectangle([0, 14, 59, 43], fill=DRED)       # 红绒靠背（全宽连续）
    d.rectangle([0, 14, 59, 15], fill=GOLD)       # 背上沿金饰
    d.rectangle([0, 42, 59, 43], fill=GOLD)       # 背下沿金饰
    for x in (2, 32):                             # 靠背金竖梃（周期 30，无缝）
        d.rectangle([x, 18, x + 5, 38], fill=GOLD)
    d.rectangle([0, 46, 59, 55], fill=GOLD)       # 金足座（全宽）
    d.rectangle([0, 46, 59, 47], fill=BLACK)
    return t


# ---------------------------------------------------------------- FC CB 条纹毯
def cb_stripe_carpet() -> Image.Image:
    """FC CB 条纹毯：CHR 实证图案 [v3暗红 x3, v2金 x1, v3暗红 x3, v0黑 x1]，节律 8 FCpx/周期。
    引擎格 60px = 16 FCpx = 2 个图案周期 -> 每格 2 道金纹(y11-15/y41-45) + 2 道黑线(y26-30/y56-59)。
    属性象限调色板 = [0F,37,27,16]（黑/灰/金/暗红）。"""
    t = Image.new("RGB", (60, 60), DRED)
    d = ImageDraw.Draw(t)
    d.rectangle([0, 11, 59, 14], fill=GOLD)      # 金横纹 1（3/16 处）
    d.rectangle([0, 26, 59, 29], fill=BLACK)     # 黑细线 1（7/16 处）
    d.rectangle([0, 41, 59, 44], fill=GOLD)      # 金横纹 2（11/16 处）
    d.rectangle([0, 56, 59, 59], fill=BLACK)     # 黑细线 2（15/16 处，与下一格顶接续）
    return t


# ---------------------------------------------------------------- 平铺组合
def grid(rows, cols, tiles) -> Image.Image:
    """tiles 按行优先填入 rows x cols 网格（tiles 数量不足时末行循环补齐由调用方保证）。"""
    img = Image.new("RGB", (cols * 60, rows * 60))
    for i, t in enumerate(tiles):
        img.paste(t, ((i % cols) * 60, (i // cols) * 60))
    return img


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)

    # FC 原图基准（32x64 -> 120x240）+ 四切片
    blk = fc_throne_block()
    blk.save(OUT / "ref_fc_throne_block.png")
    for i in range(4):
        slice_h(blk, i).save(OUT / ("ref_fc_throne_s%d.png" % (i + 1)))

    # 方案A：2 列 x 4 行（每列 = s1..s4 纵向堆叠）
    sa = opt_a_slices()
    for i, t in enumerate(sa, 1):
        t.save(OUT / ("proto_throne_s%d.png" % i))
    b3 = Image.new("RGB", (120, 240))
    for cx in range(2):
        for i, t in enumerate(sa):
            b3.paste(t, (cx * 60, i * 60))
    b3.resize((300, 600), Image.NEAREST).save(OUT / "proto_opt3_block.png")

    # 方案B：2 列 x 2 行（上行=上幅，下行=下幅）= 紧凑御座
    top, bot = opt_b_top(), opt_b_bot()
    top.save(OUT / "proto_throne_top.png")
    bot.save(OUT / "proto_throne_bot.png")
    b2 = grid(2, 2, [top, top, bot, bot])
    b2.resize((300, 300), Image.NEAREST).save(OUT / "proto_opt2_block.png")

    # 方案C：2 列 x 4 行带纹
    band = opt_c_band()
    band.save(OUT / "proto_throne_band.png")
    b1 = grid(4, 2, [band] * 8)
    b1.resize((300, 600), Image.NEAREST).save(OUT / "proto_opt1_block.png")

    # FC CB 条纹毯 6x4 平铺
    cb = cb_stripe_carpet()
    cb.save(OUT / "proto_cb_carpet.png")
    b4 = grid(4, 6, [cb] * 24)
    b4.resize((540, 360), Image.NEAREST).save(OUT / "proto_opt_cb_field.png")

    print("saved prototypes ->", OUT)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())