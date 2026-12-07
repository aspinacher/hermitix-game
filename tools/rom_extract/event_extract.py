#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
event_extract.py v2 —— 从 ROM 直接读完整事件记录（40 字节）

为什么 v1 是错的：event-records.csv 的 record_bytes_32 只存了前 32 字节（8 组），
而反汇编 $DA3B "CPY #$28" 证明一组记录是 40 字节 = 10 组。
差 2 组会漏掉 20% 的事件点。v2 直接从 ROM 读全量。

反汇编依据（fixed-bank-disasm.txt $DA17-$DA4D）：
    $DA17  LDA ($F3),Y   INY
    $DA1A  CMP $0C          第 1 字节 vs X
    $DA1E  LDA ($F3),Y   INY
    $DA21  CMP $0D          第 2 字节 vs Y
    $DA25  LDA ($F3),Y   INY
    $DA28  CMP $0E          第 3 字节 vs $0E
    $DA2C  LDA ($F3),Y   INY
    $DA2F  CMP $0F          第 4 字节 vs $0F
    $DA33  BEQ $DA41        四字节全等 → 命中($F2 bit0 置位)
    $DA35-$DA38  INY×4      不等 → 跳过下一组
    $DA3B  CPY #$28         40 字节一组
    $DA3D  BNE $DA17        继续

指针来源（M10）：
    $6500 + $1F  = tag 字节
    $8800 + $1F  = 指针低字节
    $8840 + $1F  = 指针高字节
    零页 $F4:$F3 = 记录地址

用法:
  python event_extract.py --rom .tmp/rom_capture.nes --out rotk-myriad/data/rom/event-points.json
"""

import argparse
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EVENT_CSV = ROOT / "research" / "tunshi-fc" / "数据表" / "maps" / "event-records.csv"

GROUP_SIZE = 4
GROUPS_PER_RECORD = 10
RECORD_BYTES = 40
PRG_BASE = 0x10      # iNES 头 16 字节


def prg_to_file(prg_off):
    """PRG 偏移 → 文件偏移"""
    return PRG_BASE + prg_off


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rom", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()

    rom = Path(args.rom).read_bytes()
    print(f"[event] ROM {len(rom)} 字节")

    events = []
    with open(EVENT_CSV, "r", encoding="utf-8-sig") as f:
        for row in csv.DictReader(f):
            idx = int(row["event_idx_1F"])
            tag = int(row["tag_from_6500"])
            prg = int(row["prg_offset"])
            file_off = prg_to_file(prg)
            if file_off + RECORD_BYTES > len(rom):
                print(f"[event] #{idx} 越界，跳过")
                continue
            raw = list(rom[file_off:file_off + RECORD_BYTES])

            groups = []
            for g in range(GROUPS_PER_RECORD):
                b = g * GROUP_SIZE
                x, y, e, action = raw[b:b + 4]
                if x == 0 and y == 0 and e == 0 and action == 0:
                    continue
                groups.append({"x": x, "y": y, "e": e, "action": action})

            events.append({
                "event_idx": idx,
                "tag": tag,
                "prg_offset": prg,
                "points": groups,
                "point_count": len(groups),
            })

    out = {
        "source": "ROM 直读 + fixed-bank-disasm.txt $DA17-$DA4D",
        "record_bytes": RECORD_BYTES,
        "groups_per_record": GROUPS_PER_RECORD,
        "group_format": ["x", "y", "e", "action"],
        "events": events,
    }
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    outp.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")

    total = sum(e["point_count"] for e in events)
    nonempty = sum(1 for e in events if e["point_count"] > 0)
    print(f"[event] 事件 {len(events)} 个, 非空 {nonempty} 个, 坐标点 {total} 个")
    xs = [p["x"] for e in events for p in e["points"]]
    ys = [p["y"] for e in events for p in e["points"]]
    if xs:
        print(f"[event] x 范围 {min(xs)}..{max(xs)}, y 范围 {min(ys)}..{max(ys)}")
    # x/y 直方图看是否像 tile 坐标
    for name, arr in (("x", xs), ("y", ys)):
        h = {}
        for v in arr:
            h[v] = h.get(v, 0) + 1
        top = sorted(h.items(), key=lambda kv: -kv[1])[:8]
        print(f"[event] {name} top8: " + ", ".join(f"{v}x{c}" for v, c in top))
    print(f"[event] -> {outp}")


if __name__ == "__main__":
    main()
