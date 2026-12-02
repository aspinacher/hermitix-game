# -*- coding: utf-8 -*-
"""cl39_diag_pos.py — 诊断：各 FC 瓦片值的出现位 + 帧覆盖（h033 M0-29 / h060 M42-59）。

CL-39 普查样本位选址依据：只有帧 NT 与 CSV 逐格一致的位置才能用于渲染取样。
M30-41 无可靠帧覆盖（h060 slot0-11 已被 UI 对话框覆写）。
"""
from pathlib import Path

HERE = Path(__file__).resolve().parent
FRAMES = HERE / "out" / "cl35_v7"
CSV = HERE / "out" / "cl35_map" / "full_map.csv"

rows = [ln.strip().split(",") for ln in CSV.read_text(encoding="utf-8").splitlines() if ln.strip()]

def load_nt(fid):
    b = FRAMES / fid
    return [l.strip().split(",") for l in (b.with_name(b.name + "_nt0.csv")).read_text().splitlines() if l.strip()]

nt33 = load_nt("h033_w_down_f14322_s240_9")
nt60 = load_nt("h060_w_down_f15076_s240_96")

def covered(m, c, v):
    if m <= 29:
        return nt33[m][c].upper() == v, "h033"
    if m >= 42:
        return nt60[m - 30][c].upper() == v, "h060"
    return False, "无帧"

ALL = {}
FIRST = {}
for m, row in enumerate(rows):
    for c, v in enumerate(row):
        if v == "0A":
            continue
        ALL.setdefault(v, []).append((m, c))
        if v not in FIRST:
            FIRST[v] = (m, c)

CL36_MAP = {
    "W": ["80", "90", "81", "82", "91", "92", "DE"],
    "B": ["A6", "A7", "A8", "B6", "B7", "B8", "CE", "CF", "A5", "DB", "DF"],
    "R": ["C0", "C1", "C2", "C3", "C4", "C5", "D0", "D1", "D2", "D3", "D4", "D5"],
    "C": ["E4", "E5", "F4", "F5", "83", "84", "85", "86", "93", "94", "95", "96", "DC"],
    "K": ["87", "88", "89", "98", "99", "A0", "A1", "B0", "B1", "A2", "A3", "B2"],
    "P": ["CC", "CD"],
    "S": ["97"],
}

print("== CL-39 样本位覆盖诊断（帧 NT 与 CSV 逐格一致才算合法样本位） ==")
for ch, fam in sorted(CL36_MAP.items()):
    print(f"--- {ch} ---")
    for v in fam:
        if v not in ALL:
            continue
        poss = ALL[v]
        cpos = [(m, c) for m, c in poss if covered(m, c, v)[0]]
        f = FIRST[v]
        ok = "Y" if covered(f[0], f[1], v)[0] else "N"
        print(f"  {v}: {len(poss):3d}格 覆盖{len(cpos):3d}格 first=M{f[0]}c{f[1]}({ok})  样本位: {cpos[:4]}")