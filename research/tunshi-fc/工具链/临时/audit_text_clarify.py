#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""澄清三项：glyph-table 乱码性质 / pg36-37-records 比对修正 / 控制段按段长判定"""
import csv
import io
from collections import Counter

ROOT = "D:/workspace/hermitix-game/research/tunshi-fc"
ROM = "D:/Desktop/吞食天地2 诸葛孔明传.nes"


def moji(s):
    try:
        r = s.encode("utf-8").decode("gbk")
        return r
    except Exception:
        return None


gt = list(csv.reader(io.open(ROOT + "/数据表/角色/glyph-table.csv", encoding="utf-8-sig")))
hdr, rows = gt[0], gt[1:]
print("glyph-table row0 全18列:")
for i, (h, v) in enumerate(zip(hdr, rows[0])):
    print("  [%02d] %-18s = %r" % (i, h, v[:60]))

cnt, samples = 0, []
for r in rows:
    for cell in r:
        if not cell:
            continue
        m = moji(cell)
        if m and m != cell and any("\u4e00" <= ch <= "\u9fff" for ch in m):
            cnt += 1
            if len(samples) < 3:
                samples.append((cell, m))
            break
print("\n双重编码(mojibake)行数: %d/256" % cnt)
for a, b in samples:
    print("  例: %r -> %r" % (a[:36], b[:36]))
print("confidence 分布:", dict(Counter(r[14] for r in rows)))
print("hanzi_myread 前5:", Counter(r[11] for r in rows).most_common(5))
print("hanzi_worker 前5:", Counter(r[12] for r in rows).most_common(5))
print("hanzi_old_fontmap 前5:", Counter(r[13] for r in rows).most_common(5))
agree = Counter(r[15] for r in rows)
print("agree_sources 分布 top8:", agree.most_common(8))

raw = open(ROM, "rb").read()
region = raw[0x6E0F0:0x6FD60]
seg_starts, segs = set(), []
off = 0x6E0F0
for s in region.split(b"\xff"):
    if len(s) > 0:
        seg_starts.add(off)
        segs.append((off, s))
    off += len(s) + 1

rows2 = list(csv.DictReader(io.open(ROOT + "/数据表/文本/pg36-37-records.csv", encoding="utf-8-sig")))
bad, empty_off = [], 0
for r in rows2:
    po = r["prg_offset_hex"].strip()
    if not po:
        empty_off += 1
        continue
    if (int(po, 16) in seg_starts) != (r["on_record_start"] == "Y"):
        bad.append(r["run_id"])
print("\npg36-37-records 以 prg_offset_hex 比对 ROM 段首: 不一致 %d 行 %s；空 prg_offset 行 %d"
      % (len(bad), bad[:5], empty_off))
print("cpu_addr_hex 前3:", [r["cpu_addr_hex"] for r in rows2[:3]],
      "prg_offset_hex 前3:", [r["prg_offset_hex"] for r in rows2[:3]])

ctrl, long_first, ctrl7 = Counter(), Counter(), []
for o, s in segs:
    if 0xB0 <= s[0] <= 0xBA:
        if len(s) <= 4:
            ctrl[s[0]] += 1
        elif len(s) == 7:
            ctrl7.append((hex(o), s.hex()))
        else:
            long_first[s[0]] += 1
print("\n控制段(<=4B)分布:", dict(sorted(ctrl.items())), "合计", sum(ctrl.values()))
print("首字节在B0-BA但段长>=26B(疑似数据段碰巧):", dict(long_first))
print("7B段(嵌套):", len(ctrl7), ctrl7[:2])

# 470 vs 467 差异定位：段长>=20 的计数 vs 文档 232 条 24B
print("\n数据段(>=20B): %d；其中 24B: %d（文档 §2.2 声明 232 条 24B 记录）"
      % (sum(1 for _, s in segs if len(s) >= 20), sum(1 for _, s in segs if len(s) == 24)))
print("31B 段样例:", [(hex(o), s[:6].hex()) for o, s in segs if len(s) == 31][:3])