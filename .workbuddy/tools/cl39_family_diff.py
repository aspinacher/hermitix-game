# -*- coding: utf-8 -*-
"""cl39_family_diff.py — CL-39 FC 瓦片族定量对比：区分「象限异色对」与「图案异类」。

口径：
  - 帧覆盖：h033 slot s = M(s)（M0-M29）；h060 slot s = M(s+30)（M30-M59，§2.3 实证槽12-29=M42-M59）。
    渲染前硬校验：帧 NT0[slot][col] == full_map.csv 瓦片值，错位即 fail（防错帧错位）。
  - FC 瓦片渲染：cl35_region_render.render_region（NT 槽位口径，NES 4×4 属性表 / ctrl bit4 库）；
  - 量化到游戏 palette.json（NES 64 色，御座直搬同口径）→ 7.5× NEAREST → 60×60；
  - pairwise mean_abs（三通道和/3，0-255）：
      ≤3 ≈ 同图同色 ｜ 4-30 = 异色同图（象限/调色板差）｜ >30 = 图案异类（平铺/合并不可能保真）
用法: py cl39_family_diff.py
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageStat

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from cl35_region_render import render_region  # noqa: E402

GAME = HERE.parent.parent / "rotk-myriad"
TILES = GAME / "assets" / "tiles"
OUT = HERE / "out" / "cl39"
OUT.mkdir(parents=True, exist_ok=True)
FRAMES = HERE / "out" / "cl35_v7"
CSV = HERE / "out" / "cl35_map" / "full_map.csv"

FC_TILE = 8
CELL = 60


def load_frame(frame_id: str):
    """通用帧加载：nt0 30x32 / attr 64B / pal 32B / chr.bin / ctrl。"""
    b = FRAMES / frame_id
    nt = [l.strip().split(",") for l in (b.with_name(b.name + "_nt0.csv")).read_text().splitlines() if l.strip()]
    attr = [int(x, 16) for x in (b.with_name(b.name + "_nt0_attr.txt")).read_text().strip().split(",")]
    pal_codes = [int(x, 16) for x in (b.with_name(b.name + "_pal.txt")).read_text().strip().split(",")]
    chr_d = (b.with_name(b.name + "_chr.bin")).read_bytes()
    meta = (b.with_name(b.name + "_meta.txt")).read_text(encoding="utf-8")
    mc = re.search(r"ctrl=([0-9A-Fa-f]+)", meta)
    ctrl = int(mc.group(1), 16) if mc else 0
    return nt, attr, pal_codes, chr_d, ctrl


def load_palette():
    import json
    pal = json.loads((GAME / "data" / "assets" / "palette.json").read_text(encoding="utf-8"))
    return pal["raw"]


def quantize(img: Image.Image, pal) -> Image.Image:
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y][:3]
            best, bd = None, 1 << 30
            for c in pal:
                d = (r - c[0]) ** 2 + (g - c[1]) ** 2 + (b - c[2]) ** 2
                if d < bd:
                    bd, best = d, c
            px[x, y] = (best[0], best[1], best[2])
    return img


FRAME_CACHE = {}


def fc_tile_img(m: int, col: int, pal) -> Image.Image:
    """渲染 full_map (M, col) 瓦片 → 量化 palette → 60×60。M≤29 用 h033；M≥30 用 h060（slot=M-30 恒等校验）。"""
    fid = "h033_w_down_f14322_s240_9" if m < 30 else None
    slot = m if m < 30 else m - 30
    if m >= 30:
        # h060 slot s = M(s+30)：找 slot = m-30
        fid = "h060_w_down_f15076_s240_96"
    if fid not in FRAME_CACHE:
        FRAME_CACHE[fid] = load_frame(fid)
    nt, attr, pal_codes, chr_d, ctrl = FRAME_CACHE[fid]
    val_csv = CSV_VALS[m][col]
    assert nt[slot][col].upper() == val_csv, f"帧/CSV 不一致: M{m} col{col} 帧={nt[slot][col]} CSV={val_csv}"
    im = render_region(slot, slot, col, col, (nt, attr, pal_codes, chr_d, ctrl), "ref", 1, False)
    assert im.size == (FC_TILE, FC_TILE), im.size
    q = quantize(im.convert("RGB"), pal)
    return q.resize((CELL, CELL), Image.NEAREST)


def mad(a: Image.Image, b: Image.Image) -> float:
    d = ImageChops.difference(a.convert("RGB"), b.convert("RGB"))
    return sum(ImageStat.Stat(d).mean)


def classify(v: float) -> str:
    if v <= 3:
        return "同图同色"
    if v <= 30:
        return "异色（象限/调色板差）"
    return "**图案异类**"


CSV_VALS = [ln.strip().split(",") for ln in CSV.read_text(encoding="utf-8").splitlines() if ln.strip()]
FIRST = {}
for _m, _row in enumerate(CSV_VALS):
    for _c, _v in enumerate(_row):
        if _v != "0A" and _v not in FIRST:
            FIRST[_v] = (_m, _c)


def main():
    pal = load_palette()
    print(f"[pal] {len(pal)} 色（游戏 palette.json）")
    print(f"[csv] full_map 60x32；帧口径 h033(M0-29)/h060(M30-59) slot=M/-30，渲染前 CSV 硬校验")

    # ---- 1. 象限对验证（§5 声称同图异象限） ----
    quadrant_pairs = [
        ("80", "90"), ("81", "91"), ("82", "92"),
        ("83", "93"), ("84", "94"), ("85", "95"), ("86", "96"),
        ("CC", "CD"), ("C0", "D0"), ("C5", "D5"),
        ("A6", "B6"), ("A7", "B7"), ("DE", "DF"), ("A5", "DB"),
    ]
    print("\n[1] 象限对/变体对（各取 CSV 首现位渲染，硬校验通过=取样合法）")
    for a, b in quadrant_pairs:
        ia = fc_tile_img(*FIRST[a], pal)
        ib = fc_tile_img(*FIRST[b], pal)
        v = mad(ia, ib)
        print(f"  {a}(M{FIRST[a][0]}c{FIRST[a][1]})/{b}(M{FIRST[b][0]}c{FIRST[b][1]}): "
              f"mean_abs={v:7.2f}  {classify(v)}")

    # ---- 2. 高危族内多样性 ----
    print("\n[2] 高危族族内瓦片对比（并入同字符的平铺抹匀证据）")
    fams = {
        "R 匾额(C0-C5/D0-D5)": [("C0", 6, 12), ("C3", 6, 15), ("C5", 6, 17), ("D0", 7, 13), ("D3", 7, 16), ("D5", 7, 18)],
        "B 横栏杆(CE/CF)": [("CE", 14, 10), ("CF", 14, 11), ("CE", 14, 18), ("CF", 14, 19)],
        "B 横带(A5/DB/DF/A6/A7)": [("A5", 7, 9), ("DB", 14, 9), ("DF", 14, 8), ("A6", 4, 12), ("A7", 4, 13)],
        "C 竖纹立柱(E4/E5/F4/F5)": [("E4", 6, 6), ("E5", 6, 7), ("F4", 16, 6), ("F5", 16, 7)],
        "C 大柱(83/84/85/93/DC)": [("83", 6, 2), ("84", 6, 3), ("85", 26, 2), ("93", 6, 24), ("DC", 20, 6)],
        "W 立面(DE vs 80)": [("DE", 8, 8), ("80", 3, 0)],
    }
    for fam, members in fams.items():
        imgs = {}
        for name, m, c in members:
            key = f"{name}@M{m}c{c}"
            imgs[key] = fc_tile_img(m, c, pal)
            imgs[key].save(OUT / f"tile_{name}_M{m}c{c}.png")
        keys = list(imgs)
        intra = [mad(imgs[a], imgs[b]) for i, a in enumerate(keys) for b in keys[i + 1:]]
        print(f"  {fam}: pairwise {min(intra):.1f}~{max(intra):.1f}（n={len(keys)}）")

    # ---- 3. FC 代表瓦片 vs 引擎现贴图（语义失真度） ----
    print("\n[3] FC 代表瓦片 vs 引擎现贴图（语义失真度）")
    checks = [
        ("CE 横栏杆", (14, 10), "beam.png"),
        ("A5 台沿横带", (7, 9), "beam.png"),
        ("DE 台体立面", (8, 8), "palaceWall.png"),
        ("A5 横带 vs palaceWall", (7, 9), "palaceWall.png"),
        ("E4 竖纹立柱", (6, 6), "pillar.png"),
        ("C0 匾额字带", (6, 12), "eave.png"),
        ("CC 大理石地", (6, 4), "marble.png"),
        ("87 织金红毯", (8, 12), "carpet.png"),
        ("83 大柱", (6, 2), "pillar.png"),
    ]
    for name, (m, c), tp in checks:
        p = TILES / tp
        if not p.exists():
            print(f"  {name:18s} 引擎贴图缺失 {tp}")
            continue
        v = mad(fc_tile_img(m, c, pal), Image.open(p).convert("RGB"))
        print(f"  {name:18s} vs {tp:16s} mean_abs={v:7.2f}  {classify(v)}")


if __name__ == "__main__":
    main()