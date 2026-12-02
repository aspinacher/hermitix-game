# -*- coding: utf-8 -*-
"""cl39_tile_census.py — CL-39 FC 瓦片族一致性普查：识别「单字符平铺误伤」同类风险。

背景：CL-36 御座案的根因=FC 多样瓦片族（8C-9F 八格互异）被并入单一引擎字符后平铺
（"一大堆王座"）。本脚本对 full_map.csv 全部 FC 瓦片逐族做一致性普查：
按 §6 映射表分组，统计每组内**不同 FC 瓦片值的数量**——
  多样性=1 → 单字符平铺无失真风险（同构重复）；
  多样性>1 → 平铺会把不同图案抹成重复，需按御座模式拆分或直搬。

输出：各族多样性表 + 高危清单（多样性>1 且格数>=8 的族）。
用法: py cl39_tile_census.py
"""
from __future__ import annotations

from collections import defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
CSV = HERE / "out" / "cl35_map" / "full_map.csv"

# CL-36 定稿映射（实证档 §6）：FC 瓦片族 -> 引擎字符
CL36_MAP = {
    "W": ["80", "90", "81", "82", "91", "92", "DE"],
    "B": ["A6", "A7", "A8", "B6", "B7", "B8", "CE", "CF", "A5", "DB", "DF"],
    "R": ["C0", "C1", "C2", "C3", "C4", "C5", "D0", "D1", "D2", "D3", "D4", "D5"],
    "C": ["E4", "E5", "F4", "F5", "83", "84", "85", "86", "93", "94", "95", "96", "DC"],
    "K": ["87", "88", "89", "98", "99", "A0", "A1", "B0", "B1", "A2", "A3", "B2"],
    "P": ["CC", "CD"],
    "S": ["97"],
}

def main():
    rows = [ln.strip().split(",") for ln in CSV.read_text(encoding="utf-8").splitlines() if ln.strip()]
    print(f"[csv] {len(rows)} rows x {len(rows[0])} cols (M0-M59 x cols0-31)")

    # 逐瓦片值统计（全图 + 有效区 M2-M59 cols0-29）
    allcells = defaultdict(list)      # fc_tile -> [(M, col)]
    for m, row in enumerate(rows):
        for c, v in enumerate(row):
            if v != "0A":
                allcells[v].append((m, c))

    print("\n[全图 FC 瓦片值清单]（非 0A 的全部值）")
    for v in sorted(allcells):
        print(f"  {v}: {len(allcells[v])} 格", end="")
    print()

    # 按引擎字符分组多样性
    print("\n[族一致性普查] 引擎字符 <- FC 瓦片族")
    print(f"{'字符':<4} {'族内瓦片种数':<12} {'种数/总格数':<16} 明细")
    high_risk = []
    for ch, fam in sorted(CL36_MAP.items()):
        present = {v: len(allcells[v]) for v in fam if v in allcells}
        distinct = sorted(present)
        tot = sum(present.values())
        detail = " ".join(f"{v}×{present[v]}" for v in distinct)
        flag = ""
        if len(distinct) > 1 and tot >= 8:
            flag = "  <== 高危（平铺抹匀风险）"
            high_risk.append((ch, distinct, tot, present))
        print(f"{ch:<4} {len(distinct):<12} {len(distinct)}/{tot:<14} {detail}{flag}")

    # 每族逐带检查（行/列邻接内多样性）——匾额横幅等横幅族重点
    print("\n[横幅族逐格多样性] R（匾额 rows4-5 cols12-17）与 B 横栏杆（CE/CF）")
    r_cells = [(m, c, rows[m][c]) for m in range(4, 6) for c in range(12, 18)]
    print("  R rows4-5 cols12-17:", " | ".join(f"M{m}c{c}={v}" for m, c, v in r_cells))
    bal = [(m, c, rows[m][c]) for m in range(len(rows)) for c in range(len(rows[0]))
           if rows[m][c] in ("CE", "CF")]
    print(f"  CE/CF 共 {len(bal)} 格：分布行 ", sorted({m for m, _, _ in bal}), "列 ",
          sorted({c for _, c, _ in bal}))
    ce_cols = defaultdict(set)
    for m, c, v in bal:
        ce_cols[(m // 1, v)].add(c)
    for m in sorted({m for m, _, _ in bal}):
        vals = sorted({v for mm, _, v in bal if mm == m})
        cols = sorted(c for mm, c, _ in bal if mm == m)
        vs = {v for mm, _, v in bal if mm == m}
        rowstr = " ".join(rows[m][c] for c in cols)
        print(f"    M{m} cols{cols[0]}-{cols[-1]}: {rowstr}")

    # E4/E5/F4/F5 竖纹立柱列序
    print("\n[竖纹立柱族] E4/E5/F4/F5 cols6-7/22-23")
    for c in (6, 7, 22, 23):
        vals = [f"{m}:{rows[m][c]}" for m in range(2, 60) if rows[m][c] in ("E4", "E5", "F4", "F5")]
        print(f"  col{c}: {vals}")

    print("\n[结论用途] 高危族进入 CL-39 逐瓦片直搬/拆分评估；一致性=1 的族维持单字符平铺。")


if __name__ == "__main__":
    main()