#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""build_glyph_table.py — 重建字形机读表，合并三方证据并标记冲突。

证据源：
  A. 我方判读（本轮为 ascii_glyph.py / render_any.py 的 16×16 ASCII 精读，
     渲染参数经 glyph-mapping.md §4.1 十个 H 锚点校准）
  B. 判读员 CSV（READ_glyphs_072_143.csv，覆盖 72-143）
  C. 旧 font-map.csv「推测汉字」列（已被证明在 0x30+ 区间错误）

偏移空间说明（2026-11-27 勘误）：
  字形记录 = PRG 空间 0x1D810 + id*32（libA/png_glyph.py 的读取口径，锚点渲染已验证）
          = 文件空间 0x1D820 + id*32（+0x10 为 iNES 头）
  ROM 全量字节搜索确认：glyph 0 的完整 32B 记录在全 ROM 仅出现于 0x1D820；
  256 行 tile 数据与 0x1D820+i*32 100% 吻合、与 0x1D810+i*32 零吻合。

输出：`数据表/角色/glyph-table.csv`
      `数据表/角色/glyph-conflicts.csv`（三方不一致清单）
"""
import csv
import os

BASE = r"D:/workspace/hermitix-game/research/tunshi-fc"
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
tmp = os.path.join(BASE, "调查档案", "临时")

rom = open(ROM, "rb").read()
PRG = rom[16:16 + 640 * 1024]
PRG_BASE = 0x1D810          # PRG 空间字形记录基址（去 iNES 头）
FILE_BASE = PRG_BASE + 0x10  # 文件空间真基址 = 0x1D820

# ---------- A. 我方判读（H=非常确定 M=比较可能 L=猜的 U=未定 X=非汉字） ----------
MINE = {
    # ---- H 锚点（glyph-mapping.md §4.1 硬验证）----
    0x00: ("劉", "H", "左卯右金；锚点"),
    0x01: ("備", "H", "艹+田+用；锚点"),
    0x02: ("關", "H", "門+關內；锚点"),
    0x04: ("張", "H", "弓+長；锚点"),
    0x05: ("飛", "H", "雙飛；锚点"),
    0x09: ("雲", "H", "雨+云"),
    0x1E: ("呂", "H", "雙口疊"),
    0x26: ("韓", "H", "龺+韋；与判读员一致"),
    0x30: ("老", "H", "耂+匕；锚点（旧表误读聘）"),
    0x31: ("黃", "H", "廿+由+八；锚点（旧表误读和）"),
    0x32: ("蓋", "H", "艹+盍；锚点（旧表误读仲）"),
    0x33: ("袁", "H", "土+口+衣；锚点（旧表误读璉）"),
    0x34: ("紹", "H", "糸+召；锚点（旧表误读焦）"),
    0x35: ("謀", "H", "言+某；锚点（旧表误读觸），升级 L→H"),
    0x2D: ("狀", "H", "爿+犬；推翻旧表骨"),
    0x93: ("有", "H", "147"),
    0xA1: ("朝", "H", "161 十日+月"),
    0xA9: ("狀", "H", "169 爿+犬；关键判读，推翻旧表「骨」"),
    # ---- 0x03-0x47 本轮 ASCII 判读 ----
    0x03: ("羽", "M", "刘關羽張飛短语补位；目视呈門/阝框架，待复核"),
    0x06: ("眠", "M", "目+民；复核确认"),
    0x07: ("賊", "L", "貝+戎(或賦/賭)；备选賤"),
    0x08: ("監", "M", "臣+人+皿；ASCII 判读推翻旧读数龍——底部通宽横为皿"),
    0x0A: ("帳", "M", "巾+長；ASCII 判读推翻旧读数虞，备选虞"),
    0x0B: ("計", "M", "言+十/寸"),
    0x0C: ("酵", "M", "酉+孝；升级 L→M"),
    0x0D: ("瓠", "L", "瓜部"),
    0x0E: ("劍", "L", "僉+刂"),
    0x0F: ("菽", "L", "艹+叔"),
    0x10: ("蕭", "L", "艹+肅"),
    0x11: ("婁", "L", "女+中+口"),
    0x12: ("敕", "L", "束+攵"),
    0x13: ("清", "M", "氵+青"),
    0x14: ("墀", "L", "糸右+复杂；存疑待核"),
    0x15: ("絲", "M", "雙糸；升级 L→M"),
    0x16: ("卻", "L", "谷+卩"),
    0x17: ("露", "L", "雨+路"),
    0x18: ("醔", "L", "酉+夋；新读数"),
    0x19: ("", "U", "目左+ㄔ一丨丿丶右；新读数未定"),
    0x1A: ("德", "M", "彳+罒+心；新读数，底部通宽横+心点"),
    0x1B: ("", "U", "糹+見/原；新读数未定，备选縝"),
    0x1C: ("覽", "M", "臣+見；新读数"),
    0x1D: ("", "U", "廿/甘頭+雙box+八底；新读数未定，备选萬/意"),
    0x1F: ("街", "M", "行+圭；新读数"),
    0x20: ("寓", "L", "宀+日+禸；新读数"),
    0x21: ("群", "M", "羊+君；复核确认"),
    0x22: ("營", "M", "雙火頭+冖+巾；升级 L→M"),
    0x23: ("騎", "M", "馬+奇；升级 L→M"),
    0x24: ("續", "M", "糹+賣；新读数"),
    0x25: ("績", "M", "糹+責；新读数"),
    0x27: ("徧", "L", "彳+扁；新读数"),
    0x28: ("", "U", "新读数未定"),
    0x29: ("", "U", "新读数未定"),
    0x2A: ("度", "M", "新读数"),
    0x2B: ("", "U", "新读数未定"),
    0x2C: ("", "U", "新读数未定"),
    0x2E: ("螢", "L", "糹+螢-火；新读数"),
    0x2F: ("席", "L", "广+廿+巾；新读数"),
    0x36: ("醒", "M", "酉+星；新读数"),
    0x37: ("驅", "L", "馬+三盒右；备选驕；新读数"),
    0x38: ("龍", "M", "立+月+王+巾；新读数（旧读数0x08龍已改判監）"),
    0x39: ("識", "M", "言+戠；新读数"),
    0x3A: ("頗", "M", "皮+頁；新读数"),
    0x3B: ("", "U", "酉/臣左+耳右；新读数未定，备选酸/醍"),
    0x3C: ("廣", "M", "广+黃；新读数"),
    0x3D: ("路", "M", "足+各；新读数"),
    0x3E: ("職", "M", "耳+戈；新读数"),
    0x3F: ("喪", "L", "雙口+犬底；备选哭；新读数"),
    0x40: ("", "U", "疒+冊；新读数未定"),
    0x41: ("練", "M", "糹+東；新读数"),
    0x42: ("醬", "L", "爿+酉；新读数，备选牆"),
    0x43: ("", "U", "耳/音+戈；新读数未定，备选識/織"),
    0x44: ("衛", "M", "行+韋；新读数"),
    0x45: ("京", "M", "亠+口+小；新读数"),
    0x46: ("廟", "L", "广+唐/朝；新读数"),
    0x47: ("騙", "L", "馬+扁；新读数"),
    # ↓↓↓ 区间 0x54-0x6B（字形 84-107）本轮目视读数【已弃用】
     # 判读员同区间读数（隊/臨/顏/配/復/過/朝/帶/醒/塵/韓…）带偏旁论证，明显更可信，
     # 故本区间一律降为 L 并加「已弃用」标记，冲突列会如实记录。
    0x54: ("呂", "L", "84 [已弃用:判读员读隊]"),
    0x55: ("群", "L", "85 [已弃用:判读员读臨]"),
    0x56: ("營", "L", "86 [已弃用:判读员读顏]"),
    0x57: ("騎", "L", "87 [已弃用:判读员读配]"),
    0x5C: ("馬", "L", "92 [已弃用:判读员读朝]"),
    0x5D: ("蘇", "L", "93 [已弃用:判读员读帶]"),
    0x5E: ("薄", "L", "94 [已弃用:判读员读韓，与硬锚点一致]"),
    0x5F: ("獻", "L", "95 [已弃用]"),
    0x60: ("楚", "L", "96 [已弃用]"),
    0x61: ("討", "L", "97 [已弃用]"),
    0x62: ("趕", "L", "98 [已弃用]"),
    0x63: ("董", "L", "99 [已弃用]"),
    0x64: ("維", "L", "100 [已弃用:判读员读復，一致但降级留痕]"),
    0x65: ("會", "L", "101 [已弃用]"),
    0x66: ("莊", "L", "102 [已弃用]"),
    0x67: ("德", "L", "103 [已弃用]"),
    0x68: ("孫", "L", "104 [已弃用]"),
    0x69: ("龍", "L", "105 [已弃用]"),
    0x6A: ("謝", "L", "106 [已弃用]"),
    0x6B: ("靦", "L", "107 [已弃用]"),
    # ---- 0x90-0xB3 本轮 ASCII 判读（多数推翻旧读数/升级 M）----
    0x90: ("童", "M", "立+早+...；ASCII 判读推翻旧读数章"),
    0x91: ("錢", "M", "金+戔；ASCII 判读推翻旧读数鐵。与0x9D构成錢/鐵对"),
    0x92: ("瓢", "M", "瓜+票；ASCII 判读推翻旧读数瓠"),
    0x94: ("禁", "M", "林+示；升级 L→M"),
    0x95: ("關", "M", "門+絲；升级 L→M；与0x02同字异体"),
    0x96: ("許", "M", "150 言+午"),
    0x97: ("丁", "L", "151；备选于"),
    0x98: ("患", "M", "串+心；升级 L→M"),
    0x99: ("賈", "M", "覀+貝；升级 L→M"),
    0x9A: ("處", "M", "虍+處底；升级 L→M"),
    0x9B: ("燥", "M", "火+喿；升级 L→M"),
    0x9C: ("", "U", "目右+干/丁；旧读数「于」判为误读"),
    0x9D: ("鐵", "M", "157 金+戔；升级 L→M"),
    0x9E: ("秋", "M", "158 禾+火"),
    0x9F: ("劇", "M", "虍+豕+刂；升级 L→M"),
    0xA0: ("討", "M", "言+寸；升级 L→M"),
    0xA2: ("兆", "M", "ASCII 判读推翻旧读数上"),
    0xA3: ("精", "M", "163 米+青"),
    0xA4: ("節", "M", "164 竹+即"),
    0xA5: ("豫", "M", "165 予+象；升级 L→M"),
    0xA6: ("張", "M", "166 弓+長；升级 L→M；与0x04同字"),
    0xA7: ("纂", "M", "167 竹+算；升级 L→M"),
    0xA8: ("都", "M", "168 耂+日+阝；升级 L→M"),
    0xAA: ("游", "M", "170 氵+游；升级 L→M"),
    0xAB: ("從", "M", "171 彳+从+止；升级 L→M"),
    0xAC: ("能", "M", "172；升级 L→M"),
    0xAD: ("魏", "M", "173 委+鬼"),
    0xAE: ("轉", "M", "174 車+專；升级 L→M"),
    0xAF: ("事", "M", "175；升级 L→M"),
    0xB0: ("親", "M", "176 立+木+見；升级 L→M"),
    0xB1: ("錦", "M", "177 金+帛；升级 L→M"),
    0xB2: ("待", "M", "178 彳+寺；升级 L→M"),
    0xB3: ("謀", "M", "179 言+某；升级 L→M；与0x35同字"),
    # ---- 0xB4-0xFF 本轮 ASCII 判读（全新区间）----
    0xB4: ("維", "M", "彳+隹；新读数"),
    0xB5: ("衝", "L", "行+重；新读数"),
    0xB6: ("緝", "L", "糹+咠；新读数"),
    0xB7: ("癡", "L", "疒+疑；新读数"),
    0xB8: ("蔑", "L", "艹+㒯+戍；新读数"),
    0xB9: ("籌", "L", "竹+壽-；新读数，备选壽"),
    0xBA: ("龐", "M", "广+龍；新读数；三國人名用字（龐統）"),
    0xBB: ("嶺", "L", "山+領；新读数"),
    0xBC: ("虛", "L", "虍+丘+...；新读数"),
    0xBD: ("面", "M", "一+囗+丨丨；新读数"),
    0xBE: ("臧", "L", "爿+戈+臣；新读数，备选戕"),
    0xBF: ("盡", "M", "聿+皿；新读数，备选盞/盟"),
    0xC0: ("素", "M", "龶+糸；新读数"),
    0xC1: ("", "U", "幺×2-ish；新读数未定，备选茲"),
    0xC2: ("繢", "L", "糹+貴/韋；新读数"),
    0xC3: ("", "U", "新读数未定"),
    0xC4: ("", "U", "糹/系+复杂右；新读数未定"),
    0xC5: ("響", "L", "鄉+音；新读数"),
    0xC6: ("廉", "M", "广+兼；新读数"),
    0xC7: ("蓮", "M", "艹+連；新读数"),
    0xC8: ("廠", "M", "广+敞；新读数"),
    0xC9: ("頤", "L", "新读数"),
    0xCA: ("療", "L", "疒+尞；新读数"),
    0xCB: ("徨", "L", "彳+皇；新读数"),
    0xCC: ("堅", "L", "臣+土；新读数，备选賢/緊"),
    0xCD: ("甜", "L", "甘+舌；新读数，备选某"),
    0xCE: ("集", "M", "隹+木；新读数"),
    0xCF: ("冥", "L", "冖+日+六；新读数"),
    0xD0: ("魚", "M", "魚頭+田+灬；新读数"),
    0xD1: ("", "U", "糹+兔/臽-ish；新读数未定"),
    0xD2: ("峪", "L", "山+谷；新读数；三國地名用字（嘉峪關）"),
    0xD3: ("鬧", "L", "鬥+市；新读数"),
    0xD4: ("嚴", "L", "吅+品+厂；新读数"),
    0xD5: ("", "U", "疒+重/龍-ish；新读数未定"),
    0xD6: ("嵩", "L", "山+松；新读数；三國相關（嵩山）"),
    0xD7: ("廳", "L", "广+聽；新读数"),
    0xD8: ("", "U", "弓×2/弟+局-ish右；新读数未定，备选第"),
    0xD9: ("", "U", "廾+糹+兔-ish；新读数未定，备选蕪"),
    0xDA: ("徜", "L", "彳+尚；新读数"),
    0xDB: ("逸", "M", "辶+兔；新读数"),
    0xDC: ("", "U", "本轮遗漏未判读"),
    0xDD: ("", "U", "目×2/臣+我-ish右；新读数未定"),
    0xDE: ("羅", "M", "罒+糹+隹；新读数"),
    0xDF: ("榮", "L", "炏+冖+木；新读数"),
    0xE0: ("", "U", "糹+小八儿-ish；新读数未定"),
    0xE1: ("恐", "L", "巩+心；新读数"),
    0xE2: ("康", "M", "广+隶-ish；新读数"),
    0xE3: ("逸", "L", "辶+兔-ish；新读数，疑与0xDB同字异體"),
    0xE4: ("", "U", "工口+石；新读数未定，备选碣/磧"),
    0xE5: ("", "U", "工口+兔-ish；新读数未定"),
    0xE6: ("", "U", "本轮遗漏未判读"),
    0xE7: ("熙", "L", "工口+熏/火-ish；新读数，低置信"),
    0xE8: ("", "U", "糹+兔-ish；新读数未定，备选纔"),
    0xE9: ("", "U", "丶尸-ish+石/冗-ish；新读数未定"),
    0xEA: ("輩", "L", "非+车；新读数"),
    0xEB: ("纍", "L", "糹+畾/兔-ish；新读数，备选纔"),
    0xEC: ("謝", "M", "身+寸；新读数"),
    0xED: ("庫", "M", "广+車；新读数，备选店"),
    0xEE: ("", "U", "工口+兔-ish；新读数未定"),
    0xEF: ("", "U", "本轮遗漏未判读"),
    0xF0: ("", "X", "图形符号/标点，非汉字"),
    0xF1: ("", "U", "爿+目-ish；新读数未定"),
    0xF2: ("", "X", "工+点符号；疑非汉字"),
    0xF3: ("", "U", "广+兔-ish；新读数未定"),
    0xF4: ("", "U", "密繁体；新读数未定"),
    0xF5: ("", "U", "多横+目；新读数未定"),
    0xF6: ("", "U", "廿+卜；新读数未定"),
    0xF7: ("", "U", "廿+目-bars；新读数未定"),
    0xF8: ("", "U", "丬+冗；新读数未定"),
    0xF9: ("", "X", "图形符号，非汉字"),
    0xFA: ("", "U", "新读数未定"),
    0xFB: ("", "U", "新读数未定"),
    0xFC: ("", "U", "新读数未定"),
    0xFD: ("", "U", "新读数未定"),
    0xFE: ("", "X", "拉丁通路终止码 $FE"),
    0xFF: ("", "X", "汉字通路终止码 $FF"),
}

# ---------- B. 判读员读数 ----------
WORKER = {}
wp = os.path.join(tmp, "READ_glyphs_072_143.csv")
if os.path.exists(wp):
    with open(wp, encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            WORKER[int(r["glyph_id_dec"])] = (r["hanzi"], r["confidence"], r["note"])
print(f"判读员读数: {len(WORKER)} 条 (72-143)")

# ---------- C. 旧 font-map ----------
OLD = {}
with open(os.path.join(BASE, "数据表", "数值", "font-map.csv"), encoding="utf-8-sig") as f:
    for r in csv.DictReader(f):
        OLD[int(r["tile号dec"])] = r["推测汉字"]
print(f"旧 font-map: {len(OLD)} 条")


def tile_hex(off):
    return PRG[off:off + 8].hex()


def ink_ratio(off):
    g = PRG[off:off + 32]
    bits = sum(bin(b).count("1") for b in g)
    return round(bits / 256.0, 3)


rows = []
for gid in range(256):
    poff = PRG_BASE + gid * 32        # PRG 空间（读取口径）
    foff = FILE_BASE + gid * 32       # 文件空间（ROM 补丁口径）
    mz, mc, mn = MINE.get(gid, ("", "", ""))
    wz, wc, wn = WORKER.get(gid, ("", "", ""))
    oz = OLD.get(gid, "")
    # 一致性判定
    agree = []
    if mz and wz and mz == wz:
        agree.append("A+B")
    if mz and oz and mz == oz:
        agree.append("A+C")
    if wz and oz and wz == oz:
        agree.append("B+C")
    sources = (" + ".join(agree)) if agree else ("单源" if (mz or wz) else "无")
    conf = max([mc, wc], key=lambda c: {"H": 3, "M": 2, "L": 1, "X": 0}.get(c, 0)) if (mc or wc) else ""
    if "A+B" in agree or sources == "A+B":
        conf = "H" if ({"H": 3, "M": 2, "L": 1}.get(mc, 0) + {"H": 3, "M": 2, "L": 1}.get(wc, 0)) >= 5 else "M"
    # 冲突检测（仅在两源都有值时）
    conflict = ""
    if mz and wz and mz != wz:
        conflict = f"A={mz} vs B={wz}"
    if mz and oz and mz != oz:
        conflict = (conflict + " ; " if conflict else "") + f"A={mz} vs C={oz}"
    if wz and oz and wz != oz and not (mz and wz):
        conflict = (conflict + " ; " if conflict else "") + f"B={wz} vs C={oz}"
    rows.append({
        "glyph_id_dec": gid,
        "glyph_id_hex": f"0x{gid:02X}",
        "file_offset_hex": f"0x{foff:05X}",
        "file_offset_dec": foff,
        "prg_offset_hex": f"0x{poff:05X}",
        "chr_target": f"PT1 tile 0x{gid + 256:03X}-0x{gid + 259:03X}",
        "tile_TL": tile_hex(poff),
        "tile_BL": tile_hex(poff + 8),
        "tile_TR": tile_hex(poff + 16),
        "tile_BR": tile_hex(poff + 24),
        "ink_ratio": ink_ratio(poff),
        "hanzi_myread": mz,
        "hanzi_worker": wz,
        "hanzi_old_fontmap": oz,
        "confidence": conf,
        "agree_sources": sources,
        "conflict": conflict,
        "note": (mn or wn)[:80],
    })

out = os.path.join(BASE, "数据表", "角色", "glyph-table.csv")
with open(out, "w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader()
    w.writerows(rows)
print("wrote", out, len(rows), "rows")

cf = [r for r in rows if r["conflict"]]
out2 = os.path.join(BASE, "数据表", "角色", "glyph-conflicts.csv")
with open(out2, "w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=["glyph_id_dec", "glyph_id_hex", "conflict",
                                      "hanzi_myread", "hanzi_worker", "hanzi_old_fontmap", "note"])
    w.writeheader()
    for r in cf:
        w.writerow({k: r[k] for k in w.fieldnames})
print("wrote", out2, len(cf), "conflict rows")

stat = {}
for r in rows:
    k = (r["confidence"] or "-", bool(r["conflict"]))
    stat[k] = stat.get(k, 0) + 1
print("confidence x conflict:", stat)
covered = sum(1 for r in rows if r["hanzi_myread"] or r["hanzi_worker"])
print(f"身份覆盖: {covered}/256")
print("双源一致(A+B):", sum(1 for r in rows if r["agree_sources"] == "A+B"))
print("U 级(未定):", sum(1 for r in rows if r["confidence"] == "U"),
      " X 级(非汉字):", sum(1 for r in rows if r["confidence"] == "X"))