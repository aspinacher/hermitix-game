# -*- coding: utf-8 -*-
"""cl39_matrix.py — CL-39 全瓦片系统矩阵普查：直搬优先级清单的定量依据。

相对 cl39_family_diff.py 的升级：
  1. 调色板无关的「图案索引」（象限相对 0-3）比对——颜色 mean_abs 无法区分
     「同图异色（调色板象限差）」与「图案异类」，图案索引可以（同图=0）；
  2. intra-tile 一致性：同一 FC 瓦片值在不同出现位是否同图案同色组
     （御座八分案的教训：同值不同位渲染不同也要逐位直搬）；
  3. 引擎出货地图逐格验证（engine_row = full_map_M - 2）：确认「单字符平铺
     跨多样 FC 瓦片」在 shipped map 中真实存在，并统计每字符占地格数；
  4. 象限对裁定（§5 声明复核）：pat=0 且色组不同 → 异色同图；否则图案异类。

口径：
  - 帧覆盖：h033 slot s=M(s)（M0-29）；h060 slot s=M(s+30)（仅 M42-59，M30-41 无覆盖）。
    每个样本位渲染前硬校验 帧NT[slot][col] == CSV 值。
  - FC 瓦片 8x8：CHR 两平面 → 象限相对索引 v∈0..3；色组 g 由属性表象限决定。
  - 引擎贴图：tiles.json path（data/assets 挂载点=rotk-myriad/）。
用法: py cl39_matrix.py
"""
from __future__ import annotations

import json
import re
import sys
from itertools import combinations
from pathlib import Path

from PIL import Image, ImageChops, ImageStat

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from cl35_region_render import REF_PAL, render_region  # noqa: E402

GAME = HERE.parent.parent / "rotk-myriad"
FRAMES = HERE / "out" / "cl35_v7"
CSV = HERE / "out" / "cl35_map" / "full_map.csv"
OUT = HERE / "out" / "cl39"
OUT.mkdir(parents=True, exist_ok=True)

FC_TILE = 8
CELL = 60

CL36_MAP = {
    "W": ["80", "90", "81", "82", "91", "92", "DE"],
    "B": ["A6", "A7", "A8", "B6", "B7", "B8", "CE", "CF", "A5", "DB", "DF"],
    "R": ["C0", "C1", "C2", "C3", "C4", "C5", "D0", "D1", "D2", "D3", "D4", "D5"],
    "C": ["E4", "E5", "F4", "F5", "83", "84", "85", "86", "93", "94", "95", "96", "DC"],
    "K": ["87", "88", "89", "98", "99", "A0", "A1", "B0", "B1", "A2", "A3", "B2"],
    "P": ["CC", "CD"],
    "S": ["97"],
}
VAL2CHAR = {v: ch for ch, fam in CL36_MAP.items() for v in fam}

# 引擎行 = full_map M - 2（实测：御座 M8-11→rows6-9；B 横带 M4-5→rows2-3；F4 M16→row14）
ROW_OFF = -2
N_COLS_ENGINE = 30

QUADRANT_PAIRS = [
    ("80", "90"), ("81", "91"), ("82", "92"),
    ("83", "93"), ("84", "94"), ("85", "95"), ("86", "96"),
    ("CC", "CD"), ("C0", "D0"), ("C5", "D5"),
    ("A6", "B6"), ("A7", "B7"), ("DE", "DF"), ("A5", "DB"),
]

FRAME_CACHE = {}


def load_frame(frame_id):
    if frame_id in FRAME_CACHE:
        return FRAME_CACHE[frame_id]
    b = FRAMES / frame_id
    nt = [l.strip().split(",") for l in (b.with_name(b.name + "_nt0.csv")).read_text().splitlines() if l.strip()]
    attr = [int(x, 16) for x in (b.with_name(b.name + "_nt0_attr.txt")).read_text().strip().split(",")]
    pal_codes = [int(x, 16) for x in (b.with_name(b.name + "_pal.txt")).read_text().strip().split(",")]
    chr_d = (b.with_name(b.name + "_chr.bin")).read_bytes()
    meta = (b.with_name(b.name + "_meta.txt")).read_text(encoding="utf-8")
    mc = re.search(r"ctrl=([0-9A-Fa-f]+)", meta)
    ctrl = int(mc.group(1), 16) if mc else 0
    FRAME_CACHE[frame_id] = (nt, attr, pal_codes, chr_d, ctrl)
    return FRAME_CACHE[frame_id]


CSV_VALS = [ln.strip().split(",") for ln in CSV.read_text(encoding="utf-8").splitlines() if ln.strip()]
ALLPOS = {}
for m, row in enumerate(CSV_VALS):
    for c, v in enumerate(row):
        if v != "0A":
            ALLPOS.setdefault(v, []).append((m, c))


def frame_for(m):
    if m <= 29:
        return load_frame("h033_w_down_f14322_s240_9"), m
    return load_frame("h060_w_down_f15076_s240_96"), m - 30


def covered(m, c, v):
    if 30 <= m <= 41:
        return False
    (nt, attr, _, _, _), slot = frame_for(m)
    return nt[slot][c].upper() == v


def covered_positions(v, cap=6):
    """合法样本位（帧 NT 与 CSV 逐格一致），cap 个均匀取样。"""
    poss = [p for p in ALLPOS.get(v, []) if covered(p[0], p[1], v)]
    if cap <= 1 or len(poss) <= cap:
        return poss[:cap]
    step = (len(poss) - 1) / (cap - 1)
    return [poss[round(i * step)] for i in range(cap)]


PAL_CACHE = {}
_IMG_CACHE = {}


def tile_parts(m, c):
    """FC 瓦片 (M,c) → dict(pat, group, colorgroup, quant60, refcolorgroup)。"""
    key = (m, c)
    if key in _IMG_CACHE:
        return _IMG_CACHE[key]
    v = CSV_VALS[m][c]
    (nt, attr, pal_codes, chr_d, ctrl), slot = frame_for(m)
    assert nt[slot][c].upper() == v, f"帧/CSV 不一致: M{m} col{c} 帧={nt[slot][c]} CSV={v}"
    idx = int(nt[slot][c], 16)
    base = (0x1000 if (ctrl & 0x10) else 0x0000) + (idx & 0xFF) * 16
    pat = []
    for yy in range(FC_TILE):
        b0 = chr_d[base + yy]
        b1 = chr_d[base + 8 + yy]
        for xx in range(FC_TILE):
            pat.append(((b0 >> (7 - xx)) & 1) | (((b1 >> (7 - xx)) & 1) << 1))
    # 属性表象限 → 色组
    ar, ac = slot >> 2, c >> 2
    byte = attr[ar * 8 + ac]
    shift = (4 if (slot & 2) else 0) + (2 if (c & 2) else 0)
    group = (byte >> shift) & 3
    ref_pal = [tuple(REF_PAL[pal_codes[group * 4 + i] & 0x3F]) for i in range(4)]
    game_pal = load_game_palette()
    qpal = [tuple(game_pal[pal_codes[group * 4 + i] & 0x3F]) for i in range(4)]
    # 量化色图 60x60（8x8 图案 → NEAREST 放大，源索引 = out*8//CELL）
    qcols = [nearest_game_color(c_, game_pal) for c_ in qpal]
    px = [qcols[p] for p in pat]
    img = Image.new("RGB", (CELL, CELL))
    img.putdata([px[(Y * FC_TILE // CELL) * FC_TILE + (X * FC_TILE // CELL)]
                 for Y in range(CELL) for X in range(CELL)])
    parts = {"pat": pat, "group": group, "ref_pal": ref_pal, "img": img, "pos": (m, c), "val": v}
    _IMG_CACHE[key] = parts
    return parts


def load_game_palette():
    if "pal" not in PAL_CACHE:
        pal = json.loads((GAME / "data" / "assets" / "palette.json").read_text(encoding="utf-8"))
        PAL_CACHE["pal"] = [tuple(c) for c in pal["raw"]]
    return PAL_CACHE["pal"]


def nearest_game_color(rgb, pal):
    r, g, b = rgb
    best, bd = None, 1 << 30
    for c in pal:
        d = (r - c[0]) ** 2 + (g - c[1]) ** 2 + (b - c[2]) ** 2
        if d < bd:
            bd, best = d, c
    return best


def pat_mad(pa, pb):
    """图案索引 mean_abs（0-3 标度）+ 差异像素数。"""
    diffs = [abs(a - b) for a, b in zip(pa, pb)]
    return sum(diffs) / len(diffs), sum(1 for d in diffs if d)


def mad(a, b):
    d = ImageChops.difference(a.convert("RGB"), b.convert("RGB"))
    return sum(ImageStat.Stat(d).mean)


def classify_pat(npix):
    if npix == 0:
        return "同图"
    if npix <= 4:
        return "近似同图(≤4px)"
    return "**图案异类**"


def pat_verdict(pa, ga, pb, gb, vcol):
    if pat_mad(pa, pb)[1] == 0:
        if ga == gb:
            return f"同图同色(组{ga})"
        return f"同图**异色组**(g{ga} vs g{gb}) 色差{vcol:.1f}"
    return f"**图案异类** 色差{vcol:.1f}"


def engine_char(m, c):
    r = m + ROW_OFF
    if 0 <= r < len(ENGINE_ROWS) and c < N_COLS_ENGINE:
        return ENGINE_ROWS[r][c]
    return None


def main():
    global ENGINE_ROWS, TILES_BY_CHAR
    emap = json.loads((GAME / "data" / "maps" / "xuzhou_palace.json").read_text(encoding="utf-8"))
    ENGINE_ROWS = emap["tiles"]
    TILES_BY_CHAR = {i["tile"]: i for i in json.loads((GAME / "data" / "assets" / "tiles.json").read_text(encoding="utf-8"))}

    print("== CL-39 系统矩阵普查 ==")
    print(f"[csv] full_map {len(CSV_VALS)}x{len(CSV_VALS[0])}；引擎地图 {len(ENGINE_ROWS)}x{N_COLS_ENGINE}（行偏移 {ROW_OFF}）")

    # ---- A. 帧覆盖 + 引擎逐格一致性 ----
    print("\n[A] 帧覆盖与引擎出货地图逐格验证")
    print(f"{'值':<4} {'总格':>4} {'覆盖':>4} {'引擎格':>4} {'引擎字':<5} {'逐格一致':<8} 引擎贴图")
    cov_stats = {}
    mismatch = {}
    for ch, fam in sorted(CL36_MAP.items()):
        for v in fam:
            if v not in ALLPOS:
                continue
            poss = ALLPOS[v]
            cpos = [(m, c) for m, c in poss if covered(m, c, v)]
            eng_cells = [(m, c) for m, c in poss if engine_char(m, c) is not None and CSV_VALS[m][c] != "0A"]
            bad = [(m, c) for m, c in eng_cells if engine_char(m, c) != ch]
            if bad:
                mismatch[v] = len(bad)
            tex = TILES_BY_CHAR.get(ch, {}).get("path", "-")
            cov_stats[v] = (len(poss), len(cpos))
            print(f"  {v:<4} {len(poss):>4} {len(cpos):>4} {len(eng_cells):>4} {ch:<5} "
                  f"{'OK' if not bad else f'{len(bad)}处不符':<8} {tex}")
    if mismatch:
        print(f"  !! 引擎地图与 CL36 映射不一致的瓦片值: {mismatch}")
    else:
        print("  => 引擎出货地图与 §6 定稿映射 100% 一致：单字符平铺跨多样 FC 瓦片属实。")

    # ---- B. intra-tile 一致性（同值跨位） ----
    print("\n[B] intra-tile 一致性：同一 FC 瓦片值在不同出现位（御座八分教训：同值不同位也要逐位直搬）")
    intra_risk = []
    for ch, fam in sorted(CL36_MAP.items()):
        for v in fam:
            if v not in ALLPOS:
                continue
            cpos = covered_positions(v, cap=6)
            if len(cpos) < 2:
                print(f"  {v}({ch}): 仅 {len(cpos)} 个合法位，跳过")
                continue
            parts = [tile_parts(m, c) for m, c in cpos]
            worst_p, worst_n, worst_col, worst_pair = 0.0, 0, 0.0, ""
            groups = sorted({p["group"] for p in parts})
            for i in range(len(parts)):
                for j in range(i + 1, len(parts)):
                    pm, np_ = pat_mad(parts[i]["pat"], parts[j]["pat"])
                    vc = mad(parts[i]["img"], parts[j]["img"])
                    if np_ > worst_n or (np_ == worst_n and vc > worst_col):
                        worst_p, worst_n, worst_col = pm, np_, vc
                        worst_pair = f"M{cpos[i][0]}c{cpos[i][1]}/M{cpos[j][0]}c{cpos[j][1]}"
            flag = ""
            if worst_n > 4:
                flag = "  <== 同值不同位图案不同"
                intra_risk.append((v, ch, worst_n, worst_col, len(cpos)))
            print(f"  {v}({ch}): 位{len(cpos)} 组{groups} worst pat_px={worst_n} 色差={worst_col:.1f} [{worst_pair}]{flag}")
    if intra_risk:
        print(f"  => {len(intra_risk)} 个瓦片值存在同值异位图案差异（直搬须逐位处理）")
    else:
        print("  => 所有瓦片值跨位图案一致（同值可复用单块；仅色组差异见 worst 色差）")

    # ---- C. 象限对裁定（§5 复核） ----
    print("\n[C] 象限对/变体对裁定（图案索引口径，裁判别调色板影响）")
    for a, b in QUADRANT_PAIRS:
        if a not in ALLPOS or b not in ALLPOS:
            continue
        pa_ = covered_positions(a, cap=1)
        pb_ = covered_positions(b, cap=1)
        if not pa_ or not pb_:
            print(f"  {a}/{b}: 无合法样本位")
            continue
        P = tile_parts(*pa_[0])
        Q = tile_parts(*pb_[0])
        vc = mad(P["img"], Q["img"])
        print(f"  {a}/M{pa_[0][0]}c{pa_[0][1]}(g{P['group']}) vs {b}/M{pb_[0][0]}c{pb_[0][1]}(g{Q['group']}): "
              f"pat_px={pat_mad(P['pat'], Q['pat'])[1]:3d}  {pat_verdict(P['pat'], P['group'], Q['pat'], Q['group'], vc)}")

    # ---- D. 族内 inter-tile（代表位两两） + vs 引擎现贴图 ----
    print("\n[D] 族内瓦片互异（代表位）+ vs 引擎现贴图（语义失真）")
    fam_report = {}
    for ch, fam in sorted(CL36_MAP.items()):
        reps = []
        for v in fam:
            if v not in ALLPOS:
                continue
            cp = covered_positions(v, cap=1)
            if cp:
                reps.append((v, tile_parts(*cp[0])))
        if len(reps) < 2:
            print(f"  {ch}: 代表瓦片 {len(reps)} 个，无族内对比")
            continue
        rows = []
        for (va, P), (vb, Q) in combinations(reps, 2):
            np_ = pat_mad(P["pat"], Q["pat"])[1]
            vc = mad(P["img"], Q["img"])
            rows.append((va, vb, np_, vc))
        npix_max = max(r[2] for r in rows)
        npix_med = sorted(r[2] for r in rows)[len(rows) // 2]
        col_max = max(r[3] for r in rows)
        pairs_str = " ".join(f"{a}/{b}:{n}px" for a, b, n, _ in rows[:8])
        tex = TILES_BY_CHAR.get(ch, {}).get("path", "-")
        eng_cells = sum(1 for r in ENGINE_ROWS for x in r if x == ch)
        eng_mads = []
        for v, P in reps:
            p = GAME / tex
            if p.exists():
                eng_mads.append((v, mad(P["img"], Image.open(p).convert("RGB"))))
        eng_str = " ".join(f"{v}={x:.0f}" for v, x in eng_mads[:6])
        print(f"  {ch} {TILES_BY_CHAR.get(ch,{}).get('name','?')}: 瓦片{len(reps)}种 引擎格{eng_cells} "
              f"族内pat px(max/med)={npix_max}/{npix_med} 色差max={col_max:.1f} | vs {tex.split('/')[-1]}: {eng_str}")
        print(f"      族内对: {pairs_str}{' ...' if len(rows) > 8 else ''}")
        fam_report[ch] = {"n": len(reps), "cells": eng_cells, "npix_max": npix_max,
                          "npix_med": npix_med, "col_max": col_max,
                          "eng_mads": eng_mads, "tex": tex}

    # ---- E. 直搬优先级 ----
    print("\n[E] 直搬优先级清单（严重度 = 族内图案异类度 × 占地格数 × 位置显著性）")
    SIGNIF = {"R": 10, "C": 9, "B": 8, "W": 7, "P": 6, "K": 4, "S": 2}  # 匾额/立柱/横带为建筑正面构件
    rows = []
    for ch, fr in fam_report.items():
        if fr["n"] < 2:
            continue
        severity = (fr["npix_med"] / 64.0) * fr["cells"] * (SIGNIF.get(ch, 1) / 10.0)
        rows.append((ch, fr["n"], fr["cells"], fr["npix_med"], fr["npix_max"], fr["col_max"], severity, fr))
    rows.sort(key=lambda r: -r[6])
    print(f"{'排序':<4}{'字符':<4}{'瓦片种':>5}{'引擎格':>6}{'patpx中位':>9}{'patpx最大':>9}{'色差max':>8}{'严重度':>9}  名称/贴图")
    for i, (ch, n, cells, pm, px, cm, sev, fr) in enumerate(rows, 1):
        print(f"{i:<4}{ch:<4}{n:>5}{cells:>6}{pm:>9}{px:>9}{cm:>8.1f}{sev:>9.1f}  "
              f"{TILES_BY_CHAR.get(ch,{}).get('name','?')} ({fr['tex'].split('/')[-1]})")

    print("\n[口径说明] pat_px = 图案索引(0-3 象限相对)全异像素数(0-64)；0=同图（调色板无关）")
    print("  ≤4 近似同图；>4 图案异类。色差=游戏 palette.json 量化后 RGB mean_abs×3。")
    print("  严重度仅排序用：族内中位图案差异像素占比 × 引擎字符格数 × 显著性权重。")


ENGINE_ROWS = []
TILES_BY_CHAR = {}

if __name__ == "__main__":
    main()