#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""lead 直管的文本/剧本域核查：ROM 实测 vs 文档声明 vs CSV。只读。"""
import csv
import io
import os
import sys
from collections import Counter

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))  # research/tunshi-fc
OUT = os.path.join(ROOT, "工具链", "临时", "audit_text_lead_report.txt")

lines = []


def p(s=""):
    lines.append(s)
    print(s)


raw = open(ROM, "rb").read()
assert len(raw) == 655376, len(raw)
p("== ROM 直读：页36/37 剧本记录域 ==")
# 指针表 lo/hi @ 文件 0x6DE10/0x6DF10（bank0x36 CPU $9E00/$9F00，+0x10 iNES 头）
lo = raw[0x6DE10:0x6DE10 + 256]
hi = raw[0x6DF10:0x6DF10 + 256]
ptrs = [(hi[i] << 8) | lo[i] for i in range(256)]
p("指针项数: %d；值域: $%04X-$%04X（文档声明 $A0E0-$BD15）" % (len(ptrs), min(ptrs), max(ptrs)))
p("  值分布抽样: " + " ".join("$%04X" % v for v in ptrs[:8]) + " ... " + " ".join("$%04X" % v for v in ptrs[-4:]))

# 记录流区域 文件 0x6E0F0-0x6FD5F（页0x37 CPU $A0E0-$BD4F）
region = raw[0x6E0F0:0x6FD60]
segs = region.split(b"\xff")
starts = []
off = 0x6E0F0
for s in segs:
    if len(s) > 0:
        starts.append((off, s))
    off += len(s) + 1
p("按 $FF 切分: 非空段 %d 个（文档声明 467 条）" % len(starts))
seg_start_offsets = {o for o, _ in starts}
on_head = sum(1 for v in ptrs if (0x6E000 + (v - 0xA000) + 0x10) in seg_start_offsets)
p("落在段首（记录头）的指针: %d/256（文档声明 255/256）" % on_head)
lens = Counter(len(s) for _, s in starts)
p("段长分布 top8: " + ", ".join("%dB:%d" % (l, c) for l, c in lens.most_common(8)))

# 控制记录：段首字节 $B0-$BA
ops = Counter()
ctrl_lens = Counter()
for off, s in starts:
    if 0xB0 <= s[0] <= 0xBA:
        ops[s[0]] += 1
        ctrl_lens[len(s)] += 1
doc_ops = {0xB0: 42, 0xB1: 25, 0xB2: 25, 0xB3: 30, 0xB4: 12, 0xB5: 12, 0xB7: 17, 0xB8: 24, 0xB9: 8, 0xBA: 24}
p("控制记录分布（ROM 实测 vs 剧情方案 §3 声明）:")
for op in range(0xB0, 0xBB):
    a, d = ops.get(op, 0), doc_ops.get(op, 0)
    flag = "" if a == d else "   <== 不一致"
    p("  $%02X: 实测 %3d / 文档 %3d%s" % (op, a, d, flag))
p("  实测合计 %d 段（文档 219）；实测码种 %d（文档 10：$B0-$BA 无 $B6）"
  % (sum(ops.values()), len([o for o in ops if o != 0xB6])))
p("  控制段长分布: " + ", ".join("%dB:%d" % (l, c) for l, c in sorted(ctrl_lens.items())))

# 名字槽（+0x0E 6 字形号）：对长度>=0x14 的数据段统计模式
slots = Counter()
for off, s in starts:
    if len(s) >= 0x14 and not (0xB0 <= s[0] <= 0xBA):
        key = " ".join("%02X" % b for b in s[0x0E:0x14])
        slots[key] += 1
p("数据段名字槽 top8: " + " | ".join("%s×%d" % (k, c) for k, c in slots.most_common(8)))

p("\n== pg36-37-records.csv（正本）对账 ==")
csv_path = os.path.join(ROOT, "数据表", "文本", "pg36-37-records.csv")
with io.open(csv_path, encoding="utf-8-sig") as f:
    rows = list(csv.DictReader(f))
p("行数: %d（文档 256）" % len(rows))
y_count = sum(1 for r in rows if r.get("on_record_start") == "Y")
p("on_record_start=Y: %d" % y_count)
slot_csv = Counter(r.get("glyph_slot6_hex", "") for r in rows)
p("CSV 名字槽 top5: " + " | ".join("%s×%d" % (k, c) for k, c in slot_csv.most_common(5)))
mismatch = [r["run_id"] for r in rows if (r.get("on_record_start") == "Y") !=
            ((0x6E000 + (int(r["cpu_addr_hex"], 16) - 0xA000) + 0x10) in seg_start_offsets)]
p("CSV on_record_start 与 ROM 不一致行: %d %s" % (len(mismatch), mismatch[:5]))

p("\n== 控制码 CSV vs ROM ==")
cc_path = os.path.join(ROOT, "数据表", "文本", "text-control-codes.csv")
with io.open(cc_path, encoding="utf-8-sig") as f:
    cc = list(csv.DictReader(f))
p("text-control-codes.csv %d 行:" % len(cc))
for r in cc:
    code = r.get("code", "")
    try:
        op = int(code, 16)
    except ValueError:
        continue
    if 0xB0 <= op <= 0xBA:
        p("  CSV $%s: occurrences=%s 实测=%s %s" % (code, r.get("occurrences"), ops.get(op, 0),
          "" if str(ops.get(op, 0)) == r.get("occurrences") else "<== 冲突"))

p("\n== glyph-table.csv 结构与覆盖度 ==")
gt_path = os.path.join(ROOT, "数据表", "角色", "glyph-table.csv")
with io.open(gt_path, encoding="utf-8-sig") as f:
    gt_raw = list(csv.reader(f))
hdr, gt = gt_raw[0], gt_raw[1:]
p("表头 %d 列: %s" % (len(hdr), ",".join(hdr)))
field_counts = Counter(len(r) for r in gt)
p("数据行列数分布(期望每行=表头列数): " + ", ".join("%d列:%d行" % (k, v) for k, v in field_counts.items()))
# 等级列：在超宽行里找 H/M/L/U/X 单字母列
grade_idx = None
if gt and len(gt[0]) > len(hdr):
    for ci in range(len(gt[0])):
        col = {r[ci] for r in gt if len(r) > ci}
        if col and col <= {"H", "M", "L", "U", "X"}:
            grade_idx = ci
            p("检出等级列 index=%d（超出表头宽度，表头缺列=结构缺陷）" % ci)
if grade_idx is None:
    for ci, name in enumerate(hdr):
        if "level" in name.lower() or "grade" in name.lower() or "evidence" in name.lower():
            grade_idx = ci
            p("等级列(表头内): %s" % name)
if grade_idx is not None:
    gc = Counter(r[grade_idx] for r in gt if len(r) > grade_idx)
    p("等级分布(文档声明 H22/M135/L55 + U39 + X5 = 212 覆盖): " +
      ", ".join("%s:%d" % (k, v) for k, v in sorted(gc.items())))
# 锚点
hanzi_idx = None
for ci, name in enumerate(hdr):
    if "hanzi_myread" in name or "hanzi_worker" in name:
        hanzi_idx = ci
        break
anchors = {0x00: "劉", 0x01: "備", 0x02: "關", 0x03: "羽", 0x04: "張", 0x05: "飛",
           0x30: "老", 0x31: "黃", 0x32: "蓋", 0x33: "袁", 0x34: "紹", 0x35: "謀", 0x5E: "韓", 0xA9: "狀"}
moji = 0
if hanzi_idx is not None:
    p("H 级锚点抽查(hzi列=%d):" % hanzi_idx)
    for gid, want in anchors.items():
        r = gt[gid]
        got = r[hanzi_idx] if len(r) > hanzi_idx else ""
        ok = want in got
        if not ok:
            p("  g%02X 期望 %s 实得 %r %s" % (gid, want, got, "" if ok else "<== 不符"))
        # 乱码检测
        for r in gt:
            pass
    # 乱码统计：整表含替换符/常见 mojibake 前缀
    for r in gt:
        for cell in r:
            if "\ufffd" in cell:
                moji += 1
                break
    p("含 U+FFFD 替换符的行数: %d/256" % moji)
else:
    p("未找到汉字列")

p("\n== 主字库区段 ==")
font = raw[0x1D820:0x1D820 + 8192]
nz = sum(1 for b in font if b)
p("主字库 PRG 0x1D810=文件 0x1D820 起 8192B：非零字节 %d/8192 (%.1f%%)，全零 32B 槽 %d 个"
  % (nz, nz / 8192 * 100, sum(1 for i in range(256) if not any(font[i * 32:(i + 1) * 32]))))

p("\n== 其他 CSV 行数 ==")
for rel, doc in [("角色/fontB-identity.csv", "160"), ("角色/name-pool.csv", "?"),
                 ("角色/hanzi-to-glyph.csv", "?"), ("角色/glyph-conflicts.csv", "?"),
                 ("文本/page33-index-table.csv", "93"), ("文本/scenario-runs.csv", "256"),
                 ("文本/story-segments.csv", "256"), ("文本/text-records.csv", "?"),
                 ("文本/text-control-codes.csv", "?"), ("数值/font-map.csv", "?")]:
    fp = os.path.join(ROOT, "数据表", rel)
    if os.path.exists(fp):
        n = sum(1 for _ in io.open(fp, encoding="utf-8-sig")) - 1
        p("  %s: %d 行（文档 %s）" % (rel, n, doc))
    else:
        p("  %s: 缺失（文档 %s）" % (rel, doc))

# 页33 索引表首组回验
p("\n== 页33 字形索引表回验（PRG 0x67BFA=文件 0x67C0A） ==")
seg33 = raw[0x67C0A:0x67C0A + 93 * 7]
p("文件 0x67C0A 起 651B(=93×7) 首组: " + " ".join("%02X" % b for b in seg33[:7]) + " ... 末组: " +
  " ".join("%02X" % b for b in seg33[-7:]))

p("\n== 正本/作废 CSV 的作废标注检查 ==")
for rel in ["文本/scenario-runs.csv", "文本/story-segments.csv", "文本/text-records.csv"]:
    fp = os.path.join(ROOT, "数据表", rel)
    with io.open(fp, encoding="utf-8-sig") as f:
        head = f.readline()
    p("  %s 表头: %s" % (rel, head.strip()[:120]))

with io.open(OUT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("\n[written]", OUT)