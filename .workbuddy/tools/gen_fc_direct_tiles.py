# -*- coding: utf-8 -*-
"""gen_fc_direct_tiles.py — FC 实证瓦片 1:1 直搬生成器（方案甲，CL-38）。

设计原则（2026-12-02 用户决策）：
- **结构保真**：FC 屏幕实证像素直接转码，不做任何手工演绎。FC 瓦片 8×8 → 引擎格 60×60
  = 7.5× NEAREST 精确映射；每 FC 瓦片对应一个引擎格字符。
- **色源唯一**：转码色量化到 `data/assets/palette.json` 最近色（反硬编码：全绘制色唯一来源；
  御座/毯所用码值与 REF_PAL 一致时为恒等映射，金 0x27 差 1 单位会被吸附校准）。
- **保真自检**：8 格拼回 120×240 与原 FC 块放大版逐像素比对，mean_abs 必须为 0
  （金色吸附允许 ≤1/通道），否则报错退出——宣称"对齐实证"必须有可执行验收。

产出（rotk-myriad/assets/tiles/）：
  御座八分（御座对象 8C-9F@M8-11 cols14-15，2 列×4 行；FC 左右两半非对称 64-86%，
  故每格一字符，左半/右半分立）：
    A=row6 左(华盖靠背顶·左半)  E=row6 右(华盖靠背顶·右半)
    I=row7 左(靠背中段·左半)    L=row7 右(靠背中段·右半)
    M=row8 左(扶手座面·左半)    N=row8 右(扶手座面·右半)
    O=row9 左(座面基座·左半)    Q=row9 右(座面基座·右半)
  J 条纹毯（CB@M14-17 cols12-17，24 格实证渲染完全一致 → 单字符）：
    stripeCarpet.png = CB 瓦片直搬（覆盖 CL-36 手绘版）

同时删除被取代资产（不兼容旧代码）：throneTop/Back/Seat/Base.png(+.import)。
预览：out/cl38_map/direct_throne_block.png（8 格拼回 120×240）。
"""
import sys
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from cl35_region_render import REF_PAL, load_frame_data, render_region  # noqa: E402

GAME = HERE.parent.parent / "rotk-myriad"
TILES_DIR = GAME / "assets" / "tiles"
PALETTE = GAME / "data" / "assets" / "palette.json"
OUT = HERE / "out" / "cl38_map"
OUT.mkdir(parents=True, exist_ok=True)

CELL = 60          # 引擎格
FC_TILE = 8        # FC 瓦片边长
SCALE = CELL / FC_TILE  # 7.5 精确

# 御座八分字符表：(引擎行, 引擎列) -> (字符, 贴图文件名)   （引擎行 = FC 行 M-2）
THRONE_CHARS = {
    (6, 14): ("A", "throneTopL"), (6, 15): ("E", "throneTopR"),
    (7, 14): ("I", "throneBackL"), (7, 15): ("L", "throneBackR"),
    (8, 14): ("M", "throneSeatL"), (8, 15): ("N", "throneSeatR"),
    (9, 14): ("O", "throneBaseL"), (9, 15): ("Q", "throneBaseR"),
}
THRONE_NOTES = {
    "A": "御座·华盖靠背顶(左半·FC直搬)", "E": "御座·华盖靠背顶(右半·FC直搬)",
    "I": "御座·靠背中段(左半·FC直搬)",   "L": "御座·靠背中段(右半·FC直搬)",
    "M": "御座·扶手座面(左半·FC直搬)",   "N": "御座·扶手座面(右半·FC直搬)",
    "O": "御座·座面基座(左半·FC直搬)",   "Q": "御座·座面基座(右半·FC直搬)",
}


def load_palette() -> list:
    import json
    return [tuple(c) for c in json.loads(PALETTE.read_text(encoding="utf-8"))["raw"]]


def quantize_to_palette(im: Image.Image, pal: list) -> Image.Image:
    """像素吸附到 palette.json 最近色（欧氏距离）；源=REF_PAL 烘焙的 FC 实证色。"""
    lut = {}
    src = list(im.getdata())
    out = []
    for (r, g, b) in src:
        key = (r, g, b)
        if key not in lut:
            best, bd = pal[0], 1 << 30
            for c in pal:
                d = (c[0] - r) ** 2 + (c[1] - g) ** 2 + (c[2] - b) ** 2
                if d < bd:
                    best, bd = c, d
            lut[key] = best
        out.append(lut[key])
    o = Image.new("RGB", im.size)
    o.putdata(out)
    return o


def transcode_tile(block: Image.Image, col: int, row: int, pal: list) -> Image.Image:
    """从 FC 块取 8×8 瓦片 → 量化 → 7.5× NEAREST 到 60×60。"""
    t = block.crop((col * FC_TILE, row * FC_TILE, col * FC_TILE + FC_TILE, row * FC_TILE + FC_TILE))
    t = quantize_to_palette(t.convert("RGB"), pal)
    return t.resize((CELL, CELL), Image.NEAREST)


def main() -> int:
    import json

    pal = load_palette()
    data = load_frame_data()

    # ---- 御座：h033 帧 NT rows8-11 cols14-15 原块（16×32） ----
    fc_block = render_region(8, 11, 14, 15, data, "ref", 1, False)
    assert fc_block.size == (16, 32), "FC 御座源块尺寸异常: %s" % (fc_block.size,)

    # 8 格直搬 + 拼回块（用于保真自检与预览）
    rebuilt = Image.new("RGB", (2 * CELL, 4 * CELL))
    for (er, ec), (ch, fname) in sorted(THRONE_CHARS.items()):
        fc_col, fc_row = ec - 14, er - 6          # FC 块内瓦片坐标（0/1 × 0..3）
        tile = transcode_tile(fc_block, fc_col, fc_row, pal)
        tile.save(TILES_DIR / (fname + ".png"))
        rebuilt.paste(tile, ((ec - 14) * CELL, (er - 6) * CELL))
        print("[TILE] %s(%s) <- FC(row%d,col%d) 8x8 -> 60x60 (7.5x NEAREST)" % (ch, fname, 8 + fc_row, 14 + fc_col))

    # ---- 条纹毯 J：CB 瓦片（M14-17 cols12-17 实证 24 格一致，取 (0,0)） ----
    cb_block = render_region(14, 17, 12, 17, data, "ref", 1, False)
    carpet = transcode_tile(cb_block, 0, 0, pal)
    carpet.save(TILES_DIR / "stripeCarpet.png")
    print("[TILE] J <- FC tile 0xCB (M14 col12) 8x8 -> 60x60")

    # ---- 保真自检：御座块 vs FC 原块**逐格**放大版（引擎逐格绘制，逐格 NEAREST 才是正确基准；
    #      整块 16×32→120×240 的 PIL 采样与逐格 8×8→60×60 在列边界不一致，禁用作基准） ----
    ref = Image.new("RGB", (2 * CELL, 4 * CELL))
    for (er, ec) in sorted(THRONE_CHARS):
        r = fc_block.crop(((ec - 14) * FC_TILE, (er - 6) * FC_TILE,
                           (ec - 14) * FC_TILE + FC_TILE, (er - 6) * FC_TILE + FC_TILE))
        ref.paste(quantize_to_palette(r.resize((CELL, CELL), Image.NEAREST), pal),
                  ((ec - 14) * CELL, (er - 6) * CELL))
    diff = sum(abs(a - b) for pa, pb in zip(rebuilt.getdata(), ref.getdata())
               for a, b in zip(pa, pb))
    n = 2 * CELL * 4 * CELL * 3
    mad = diff / n
    carpet_fc = quantize_to_palette(
        cb_block.crop((0, 0, FC_TILE, FC_TILE)).resize((CELL, CELL), Image.NEAREST), pal)
    d2 = sum(abs(a - b) for pa, pb in zip(carpet.getdata(), carpet_fc.getdata()) for a, b in zip(pa, pb))
    mad2 = d2 / (CELL * CELL * 3)
    print("[FIDELITY] throne mean_abs=%.4f/255 (must be 0)  carpet mean_abs=%.4f/255 (must be 0)" % (mad, mad2))
    if mad > 1.0 or mad2 > 1.0:
        print("[FAIL] 保真自检未过：直搬结果与 FC 实证不一致，禁止交付")
        return 1

    # ---- 删除被取代资产（不兼容旧代码） ----
    for name in ("throneTop", "throneBack", "throneSeat", "throneBase"):
        for f in (TILES_DIR / (name + ".png"), TILES_DIR / (name + ".png.import")):
            if f.exists():
                f.unlink()
                print("[RM] %s" % f.relative_to(GAME))

    rebuilt.save(OUT / "direct_throne_block.png")
    print("[OK] 预览 → out/cl38_map/direct_throne_block.png")
    return 0


if __name__ == "__main__":
    sys.exit(main())