#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
页36/页37 剧本记录域 —— 正误对齐定案 + 256 条指针记录重新解码

【本脚本要解决的错误】
早前 stats-analyst 版 `数据表/文本/scenario-runs.csv` / `story-segments.csv`
把页36 `$9E00`(lo)/`$9F00`(hi) 组成的 16 位值用 `bank37基址 + (ptr − $8000)` 换算，
得到 run 0 的 prg_offset = 0x06E2CB。实证该换算错，正确公式为
`0x6E010 + (ptr − $A000)`：

  1) 该 16 位序列单调递增、步长恒为 0x1E（E0 FA 17 34 52 70 8E ...），是**排序地址表**；
  2) 值域 $A0E0-$BD15 本来就是 CPU 地址：切页例程 `$C6E5` 把 16KB 窗口拆成
     $8000=页0x36 / $A000=页0x37（`$C723 STA $8000` / `$C72B LDA #$07` / `ADC #$01` /
     `STA $8001`，即 r6=bank、r7=bank+1）⇒ 指针落在页0x37 的 $A000 窗口，
     文件偏移 = 0x6E010 + (ptr − $A000)，run 0 = 0x6E0F0；
  3) 按此公式 256 个偏移有 **255/256** 精确落在页0x37 记录流的记录头；
  4) 旧换算把 $A000 窗口地址当 $8000 窗口地址（整体多算 0x2000），且其字形串取的是
     记录体前 8 字节（头+参数）而非 +0x0E 起的 6 字节名字槽 ⇒ `stringA_decoded` /
     `stage_label` 等列是错误偏移 + 错误字段读出的乱码。
  演示验证：`$C00F LDA #$36 / JSR $C6E5 / LDA $9E00,Y → $F3 / LDA $9F00,Y → $F4`，
  渲染器随后全部经 `LDA ($F3),Y` 取记录字节（见 `调查档案/xref-c000-analysis.md` §2）。

本 CSV 的 `cpu_addr_hex`（= ptr−$2000）是同一物理字节的 $8000 窗口等价位；
`prg_offset_hex` 是正确文件偏移，可直接施工；`wrong_offset_hex` 是旧换算值（+0x2000）。

【页37 记录流拓扑（原始字节直读）】
流 = 页0x37 CPU $A0E0-$BD15（文件 0x6E0F0-0x6FD25，7221B），按 $FF 切 467 条：
  [24/20B 数据体] $FF   ← 主记录
  [1-4B 控制记录] $FF   ← 首字节 $B0-$BA（10 种）
24B 数据体布局：
  +0x00..+0x05  6B 头（近记录常同，如 00 20 C8 82 10 00）
  +0x06..+0x0D  8B 参数
  +0x0E..+0x13  6B **字形号槽**（6 个连续字形号段，如 00-05 / 06-0B / A9×6）
  +0x14..+0x17  4B 尾参

输出：`数据表/文本/pg36-37-records.csv`（256 行 = 256 个指针项，正误两份偏移对照）
纯标准库。
"""

import csv
import os
import json

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/文本/pg36-37-records.csv'
GLYPH_TABLE = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv'

BANK36_LO = 0x6DE10   # 页36 CPU $9E00
BANK36_HI = 0x6DF10   # 页36 CPU $9F00
BANK37_BASE = 0x37 * 0x2000 + 0x10   # 0x6E010
STREAM_CPU_LO = 0x80E0
STREAM_CPU_HI = 0x9D15
PTR_BIAS = 0x2000

d = open(ROM, 'rb').read()


def off(cpu):
    """bank 0x37 页0 CPU 地址 → 文件偏移"""
    return BANK37_BASE + (cpu - 0x8000)


def hx(b):
    return ' '.join('%02X' % x for x in b)


# ---------- 字形身份查找 ----------
ident = {}
with open(GLYPH_TABLE, encoding='utf-8-sig') as f:
    for r in csv.DictReader(f):
        g = int(r['glyph_id_dec'])
        worker = r.get('hanzi_worker', '').strip()
        mine = r.get('hanzi_myread', '').strip()
        old = r.get('hanzi_old_fontmap', '').strip()
        # 优先判读员读数（72-143 区间质量最高），其次本次目视，最后旧表（标 <old>）
        if worker:
            ident[g] = (worker, 'B')
        elif mine:
            ident[g] = (mine, 'A')
        elif old:
            ident[g] = (old, 'C')
        else:
            ident[g] = ('', '-')


def dec_glyphs(bs):
    """字节序列 → 汉字串（未知位标 <gXX>，并标注身份来源）"""
    s = ''
    src = set()
    for b in bs:
        if b == 0x00 or b == 0xFF or b == 0xFE:
            s += '·'
            continue
        h, k = ident.get(b, ('', '-'))
        if h:
            s += h
            src.add(k)
        else:
            s += '<g%02X>' % b
    return s, '/'.join(sorted(src)) or '-'


# ---------- 记录流切分 ----------
stream = d[off(STREAM_CPU_LO):off(STREAM_CPU_HI)]
rec_ranges = []
start = 0
for i, b in enumerate(stream):
    if b == 0xFF:
        rec_ranges.append((start, i))   # [start, i) 数据 + i 处的 FF
        start = i + 1
rec_ranges.append((start, len(stream)))
rec_starts = {STREAM_CPU_LO + s for s, _ in rec_ranges}

# ---------- 指针表 ----------
lo = d[BANK36_LO:BANK36_LO + 256]
hi = d[BANK36_HI:BANK36_HI + 256]

rows = []
for i in range(256):
    stored = lo[i] | (hi[i] << 8)
    cpu = stored - PTR_BIAS
    ok = cpu in rec_starts
    wrong_off = BANK37_BASE + (stored - 0x8000)     # 旧读法的偏移（+0x2000 偏差）
    right_off = off(cpu) if ok else ''
    if ok:
        # 取该记录 + 紧随其后的控制记录（若有）
        k = [j for j, (s, _) in enumerate(rec_ranges) if s == cpu - STREAM_CPU_LO][0]
        body = stream[rec_ranges[k][0]:rec_ranges[k][1]]
        ctrl = ''
        if k + 1 < len(rec_ranges):
            ns, ne = rec_ranges[k + 1]
            if 1 <= ne - ns <= 6:
                ctrl = stream[ns:ne]
        body_hex = hx(body)
        if len(body) >= 24:
            head, params, slot, tail = body[0:6], body[6:14], body[14:20], body[20:24]
        else:
            head, params, slot, tail = body, b'', b'', b''
        slot_dec, slot_src = dec_glyphs(slot)
        ctrl_dec, ctrl_src = dec_glyphs([b for b in ctrl if b not in (0xFF,)]) if ctrl else ('', '-')
        rows.append({
            'run_id': i,
            'ptr_stored_hex': '%04X' % stored,
            'cpu_addr_hex': '%04X' % cpu,
            'prg_offset_hex': '%06X' % off(cpu),
            'wrong_offset_hex': '%06X' % wrong_off,
            'on_record_start': 'Y' if ok else 'N',
            'record_len': len(body),
            'head6_hex': hx(head),
            'params8_hex': hx(params),
            'glyph_slot6_hex': hx(slot),
            'glyph_slot6_decoded': slot_dec,
            'slot_identity_src': slot_src,
            'ctrl_hex': hx(ctrl),
            'ctrl_decoded': ctrl_dec,
            'tail4_hex': hx(tail),
            'full_record_hex': body_hex,
        })
    else:
        rows.append({
            'run_id': i, 'ptr_stored_hex': '%04X' % stored,
            'cpu_addr_hex': '%04X' % cpu, 'prg_offset_hex': '',
            'wrong_offset_hex': '%06X' % wrong_off,
            'on_record_start': 'N', 'record_len': '', 'head6_hex': '',
            'params8_hex': '', 'glyph_slot6_hex': '', 'glyph_slot6_decoded': '',
            'slot_identity_src': '-', 'ctrl_hex': '', 'ctrl_decoded': '',
            'tail4_hex': '', 'full_record_hex': '',
        })

os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, 'w', newline='', encoding='utf-8-sig') as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader()
    w.writerows(rows)

n_ok = sum(1 for r in rows if r['on_record_start'] == 'Y')
print('records:', len(rows), 'aligned:', n_ok)
print('ptr range %04X-%04X' % (min(int(r['ptr_stored_hex'], 16) for r in rows),
                               max(int(r['ptr_stored_hex'], 16) for r in rows)))
print('correct prg_offset range %s-%s' % (rows[0]['prg_offset_hex'], rows[-1]['prg_offset_hex']))
print('wrote', OUT)
print()
print('样例（前 8 条字形槽解码）:')
for r in rows[:8]:
    print(' run%-3d %s %-14s %s' % (r['run_id'], r['glyph_slot6_hex'], r['glyph_slot6_decoded'], r['ctrl_decoded']))