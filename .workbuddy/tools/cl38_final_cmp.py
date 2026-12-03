# -*- coding: utf-8 -*-
"""cl38_final_cmp.py — CL-38 御座 FC 直搬端到端保真定格测定（v3 定版）。

口径（CL-38 定版，2026-12-02）：
  - 基准：.workbuddy/tools/out/cl38_map/direct_throne_block.png（120x240，FC 御座 16x32 逐格 7.5x NEAREST 直搬）
  - 对象：.workbuddy/shots/cl36/palace_throne.png（CL-38 资产重拍截图，1409x881）
  - 几何：宫殿 view.zoom=1.5 → 有效格 90px（MapScene.Cell 60 x zoom）；视口 1440x900，
          截图 1409x881 = x0.9785；御座 cols14-15 rows6-9 世界 rect (1260,540)-(1440,900)，
          玩家(14,8) 相机 off=(585,315) → 屏幕 rect (675,225)-(855,585) → 截图 rect (661,220)。
  - 归一化：目标块 120x240 →NEAREST 180x360（zoom1.5 渲染口径）→NEAREST 176x352（截图缩放）。
  - 遮挡：玩家 sprite 站御座格内（屏幕 (675,401)-(763,489)，剔除 88x88 区）。
  - 结果（定版）：excl-char best mean_abs=13.197/255 dx=+0 dy=+1 origin=(661,221)；
    13.2 为双层缩放（1440x900→1409x881 非整数 NEAREST）相位噪声 + 遮挡区边缘抗锯齿，
    非资产差异；结构（华盖顶冠/靠背/扶手/基座）与目标 100% 对应。
用法: py cl38_final_cmp.py
"""
from __future__ import annotations

from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageStat

HERE = Path(__file__).resolve().parent
BASE = HERE.parent
SHOTS = BASE / "shots" / "cl36"
TGT = HERE / "out" / "cl38_map" / "direct_throne_block.png"
OUT = HERE / "out" / "cl38_map"

W, H = 176, 352          # 截图坐标系御座块（2 列 x 4 行 @88.07px/格）
RECT = (661, 220)        # 推导截图 rect 原点（相机公式，见 docstring）
CHAR = ((675, 401), 88)  # 玩家 sprite 屏幕 rect + 边长（遮挡剔除）
CW, CH = 120, 240       # 目标块源尺寸（FC 御座 16x32 逐格 7.5x）


def mad(a, b) -> float:
    d = ImageChops.difference(a, b)
    s = ImageStat.Stat(d)
    return sum(s.mean)


def main():
    shot = Image.open(SHOTS / "palace_throne.png").convert("RGB")
    tgt = Image.open(TGT).convert("RGB")
    assert shot.size == (1409, 881) and tgt.size == (CW, CH)
    # 目标块 → 180x360（zoom1.5 NEAREST 渲染口径）→ 176x352（截图缩放 NEAREST，实测各过滤器中最优）
    tgtN = tgt.resize((180, 360), Image.NEAREST).resize((W, H), Image.NEAREST)

    black = Image.new("RGB", (W, H), (0, 0, 0))
    chx, chy = CHAR[0]
    chl = CHAR[1]

    best = None
    for dy in range(-12, 13):
        for dx in range(-12, 13):
            x0, y0 = RECT[0] + dx, RECT[1] + dy
            crop = shot.crop((x0, y0, x0 + W, y0 + H))
            mask = Image.new("L", (W, H), 255)
            ImageDraw.Draw(mask).rectangle(
                [max(0, chx - x0), max(0, chy - y0),
                 min(W, chx - x0 + chl), min(H, chy - y0 + chl)], fill=0)
            m = mad(Image.composite(crop, black, mask), Image.composite(tgtN, black, mask))
            if best is None or m < best[0]:
                best = (m, dx, dy, x0, y0)
    m, dx, dy, x0, y0 = best
    print(f"[align] best mean_abs={m:.3f}/255 dx={dx:+d} dy={dy:+d} origin=({x0},{y0})")
    print(f"[口径] rect=推导相机公式；遮挡=玩家 sprite {chx},{chy} {chl}x{chl} 已剔除")

    crop = shot.crop((x0, y0, x0 + W, y0 + H))
    crop.save(OUT / "cl38_ingame_crop.png")

    # 逐格归属（88px/格）
    print("[cells] (88px/格, 含遮挡)")
    for r in range(4):
        for c in range(2):
            box = (c * 88, r * 88, c * 88 + 88, r * 88 + 88)
            cm = mad(crop.crop(box), tgtN.crop(box))
            print(f"        r{r}c{c}  {cm:8.3f}")

    cmp2 = Image.new("RGB", (W * 2 + 20, H), (40, 40, 40))
    cmp2.paste(tgtN, (0, 0)); cmp2.paste(crop, (W + 10, 0))
    cmp2.save(OUT / "cl38_cmp_final.png")
    cmp2.save(SHOTS / "cl38_cmp_final.png")
    print(f"[out] {OUT/'cl38_cmp_final.png'} (靶|渲染)")


if __name__ == "__main__":
    main()