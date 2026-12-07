#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""map_event_map.py —— 解出「地图号 -> event_idx」映射（ROM 直读）

反汇编依据（fixed-bank-disasm.txt，字节级复核 $F29D-$F2AE）：
    $F29D  A0 19     LDY #$19          Y = 25
    $F29F  A5 47     LDA $47           A = 地图号
    $F2A1  D9 B0 F2  CMP $F2B0,Y       A vs thr[Y]
    $F2A3  F0 05     BEQ $F2AB         相等 -> 跳 $F2AB
    $F2A5  88        DEY               不等 -> Y--
    $F2A6  10 F6     BPL $F29F         Y >= 0 继续
    $F2A9  A0 0F     LDY #$0F          兜底 Y = 15
    $F2AB  84 1F     STY $1F           event_idx = Y
    $F2AD  4C 12 C7  JMP $C712

关键：$F2A3 是 F0 = BEQ（相等跳转），不是 BCS。
同时解出 $48（瓦片色组）来源（$F283-$F292）：
    $48 = bit0 ? (B700[m>>1] & 0x0F) : ((B700[m>>1] >> 4) & 0x0F)

用法:
  python map_event_map.py --rom .tmp/rom_capture.nes --out rotk-myriad/data/rom/map-event-map.json
"""

import argparse
import json
from pathlib import Path

PRG_BASE = 0x10
FIXED_BANK_PRG = 39 * 16384
CPU_BASE = 0xC000
THR_TABLE_ADDR = 0xF2B0
THR_TABLE_LEN = 26
B700_TABLE_ADDR = 0xB700
B700_TABLE_LEN = 128
FALLBACK_EVENT = 15


def read_fixed(rom, addr, n):
    off = PRG_BASE + FIXED_BANK_PRG + (addr - CPU_BASE)
    if off < 0 or off + n > len(rom):
        raise ValueError("address out of range")
    return list(rom[off:off + n])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rom", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()

    rom = Path(args.rom).read_bytes()
    print("[map-ev] ROM %d bytes" % len(rom))

    thr = read_fixed(rom, THR_TABLE_ADDR, THR_TABLE_LEN)
    b700 = read_fixed(rom, B700_TABLE_ADDR, B700_TABLE_LEN)
    print("[map-ev] thr table: " + " ".join("%02X" % v for v in thr))

    map_to_ev = {}
    for y in range(THR_TABLE_LEN - 1, -1, -1):
        m = thr[y]
        if m in map_to_ev:
            continue
        map_to_ev[m] = y

    def group_of(map_id):
        idx = map_id >> 1
        if idx >= len(b700):
            return None
        b = b700[idx]
        return (b & 0x0F) if (map_id & 1) else ((b >> 4) & 0x0F)

    rows = []
    for m in sorted(map_to_ev):
        rows.append({
            "map_id": m,
            "event_idx": map_to_ev[m],
            "tile_group": group_of(m),
        })

    out = {
        "source": "ROM @ $F2B0/$B700 + byte-level disasm $F29D-$F2AE",
        "threshold_table": thr,
        "fallback_event": FALLBACK_EVENT,
        "note": "map not in thr -> event_idx falls back to 15",
        "map_to_event": rows,
    }
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    outp.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")

    print("[map-ev] maps with events: %d" % len(rows))
    for r in rows:
        print("  map %3d -> event %2d, group %s" % (r["map_id"], r["event_idx"], r["tile_group"]))
    print("[map-ev] -> %s" % outp)


if __name__ == "__main__":
    main()