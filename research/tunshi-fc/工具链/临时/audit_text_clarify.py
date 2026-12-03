#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""澄清三项：glyph-table 乱码性质 / pg36-37-records 比对修正 / 控制段按段长判定

2026-11-29 勘误（本脚本旧版误报）：
旧版用 `s.encode("utf-8").decode("gbk")` 探测「双重编码」——该变换对**正确编码的 UTF-8 中文同样会产出
乱码**（不可逆损失变换），凡含汉字的单元格都会被判为乱码，得出「205/256 行 mojibake」的假阳性结论。
正确判据（现版）：
  a) 文件原始字节以 strict UTF-8 解码无错误、无 U+FFFD；
  b) 已知期望值抽检（如 agree_sources 应为「单源」）实读命中；
  c) 真正双重编码的文本特征是**解码失败/替换符**或十进制以上异常高位串，本文件均不满足。
"""
import csv
import io
from collections import Counter

ROOT = "D:/workspace/hermitix-game/research/tunshi-fc"
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')


def encoding_health(path):
    raw = open(path, "rb").read()
    try:
        t = raw.decode("utf-8")
    except UnicodeDecodeError as e:
        return "UTF-8 strict 解码失败: %s" % e
    n_fffd = t.count("\ufffd")
    return "strict-UTF-8 OK; U+FFFD=%d; bytes=%d" % (n_fffd, len(raw))


gt = list(csv.reader(io.open(ROOT + "/数据表/角色/glyph-table.csv", encoding="utf-8-sig")))
hdr, rows = gt[0], gt[1:]
print("glyph-table row0 全18列:")
for i, (h, v) in enumerate(zip(hdr, rows[0])):
    print("  [%02d] %-18s = %r" % (i, h, v[:60]))

print("\n[编码健康检查] 角色/glyph-table.csv:", encoding_health(ROOT + "/数据表/角色/glyph-table.csv"))
print("[编码健康检查] 文本/pg36-37-records.csv:", encoding_health(ROOT + "/数据表/文本/pg36-37-records.csv"))
# 期望值抽检（旧假阳性声称 '单源'->'鍗曟簮'）
agree_col = hdr.index("agree_sources")
vals = Counter(r[agree_col] for r in rows)
print("agree_sources 实读分布 top5:", vals.most_common(5))
print("旧版声称的乱码对 '鍗曟簮' 是否为实读值:", "鍗曟簮" in vals)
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