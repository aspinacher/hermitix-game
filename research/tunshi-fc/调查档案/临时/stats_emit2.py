# 只读生成器：menu-strings.csv（bank12 记录码界面）+ 三个域 CSV（characters/monsters/items）
import glob, hashlib, csv, os
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
assert len(data) == 655376
OUT = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值'

# ---------- 1. bank12 菜单字符串表：按 8 瓦片(=2 汉字)定长记录 + 00 终止切分 ----------
def split_menustrings(start, end):
    recs = []
    i = start
    while i < end:
        # 跳过 00 填充
        while i < end and data[i] == 0x00:
            i += 1
        if i >= end:
            break
        recs.append(i)
        i += 8
    return recs

starts = split_menustrings(0x31880, 0x31B00)
rows = []
for k, s in enumerate(starts):
    rec = data[s:s+8]
    if len(rec) < 8:
        break
    tiles = ' '.join('%02X' % b for b in rec)
    rows.append({
        'record_index': k,
        'file_offset_hex': '0x%05X' % s,
        'file_offset_dec': s,
        'cpu_addr': '$%04X' % (0x8000 + (s - 0x10) % 0x4000),
        'bank': (s - 0x10) // 0x4000,
        'record_len_tiles': 8,
        'hex_bytes': tiles,
        'tile_values_dec': ' '.join(str(b) for b in rec),
        'kanji_count': 2,
        'tile_grouping': ' | '.join(' '.join('%02X' % b for b in rec[j:j+4]) for j in (0, 4)),
        'field_semantics': '8 个连续瓦片号 = 2 个 16x16 汉字（4 瓦片/汉字）；语义待瓦片->字形映射后判定',
        'evidence_type': 'O',
        'confidence': 'medium',
        'notes': '定长 8 瓦片 + 00 终止，bank12 记录码界面候选字符；瓦片号需 CHR-RAM 字形表反查（见 analysis-4-数值.md 未决问题 U-04）',
    })
with open(os.path.join(OUT, 'menu-strings-bank12.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader(); w.writerows(rows)
print('menu-strings-bank12.csv rows =', len(rows))

# ---------- 2. 三个域 CSV：诚实 NOT_LOCATED + 该域候选 ----------
DOM_HDR = ['domain','status','summary','located_range_in_prg','excluded_ranges_and_reason',
           'candidate_table_ids','hex_evidence_sample','evidence_type','confidence','next_step']

EXCLUDED = ('全 PRG 40×16KB=640KB（文件 0x10-0x9FFFF）已按六路排查：'
            '(1) 块画像 small/uniq/maxrun/code/txt；'
            '(2) stride=4/6/8/10/12/14/16/18/20/24 定长记录检测（>=85% 字节<100 且 >=1 列有 >=6 种取值，>=20 行）；'
            '(3) 阶梯/常数列扫描；'
            '(4) 反汇编 abs,X/abs,Y/(zp),Y 基址+索引引用 census（bank11/17/20/28/29/30/39 全覆盖）；'
            '(5) 数据洞枚举（代码未覆盖区）；'
            '(6) ASL 链 + ADC #imm 步长即时数 census。'
            '结果：无一条同时满足"定宽记录 + 小数值属性列 + 被固定/切换 bank 以基址+索引寻址"的 RPG 属性数组。'
            'bank20 0x52D10($AD00) 命中最强，但已确认为 MMC3 页分配表（JSR $C6FE 前后 + LSR x6）。')

doms = [
 ('characters（武将/角色属性表：姓名+攻/防/速/技/智/兵力/HP）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'E-FIX-01,E-FIX-02,B11-07,B20-02',
  '02 04 06 06 08 03 05 06 08 0A 04 04 06 08 0A', 'O',
  'high（阴性结论）/ low（候选语义）',
  '用 nesemu/play.py 在角色状态界面 dump RAM 页 $0300-$06FF，反查写入源 ROM 地址（唯一尚未使用的路径）'),
 ('characters_levelup（每级成长曲线）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'E-FIX-01,E-FIX-02,E-FIX-04,B11-01',
  '00 03 06 09 0C 0F 12 15 18 1B 1E 21 24 27 2A 2D', 'O',
  'high（阴性结论）/ low（候选语义）',
  '同上：运行时 dump；或按 bank39 固定 bank 0x9C010-0x9FFFF 内 48B/24 档阈值阶梯 E-FIX-04 反查其读取点'),
 ('monsters（敌人数据表：敌将/敌兵属性）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'B11-01,B11-07,B20-01,B20-02,B30-01,B30-02',
  '0C 16 22 2A 04 0D 18 23 2C 02 11 1C 26 2E 01 06', 'O',
  'high（阴性结论）/ low（候选语义）',
  'bank11 是战斗引擎（$0700 起 8 字节步长对象数组，6 槽；CPX #$28/#$29 边界）；应先 dump 该 RAM 数组反查 ROM 源'),
 ('items（物品/道具表：名称+效果+价格）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'E-FIX-04,B11-08,B17-01,B17-02',
  '01 01 01 01 01 00 00 00 00 00 00 00 00 00 01 00', 'O',
  'high（阴性结论）/ low（候选语义）',
  '文本为瓦片号编码，物品名应落在低字节游程中；先用 CHR-RAM 字形表建立瓦片号->汉字反查，再配对属性记录'),
 ('skills（技/术/阵法表：名称+效果+消耗+伤害公式参数）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'B11-01,B11-05,B11-06',
  '0,1,2..12,14,15,16,18,19,20,22,24,27,30,35,40,48,60,80,126,127,254,255', 'O',
  'high（阴性结论）/ medium（B11-01 语义）',
  'bank11 $8933 32 项非线性表经 SBC 折算，是最可能的"伤害/防御公式参数"；需运行时验证'),
 ('money_score（金钱/分数相关常量）', 'NOT_LOCATED', EXCLUDED,
  '未分段排除——全 PRG 六路排查均为阴性',
  'E-FIX-04',
  '180..5000 共 24 档（u16 LE: B4 00 C8 00 DC 00 FA 00 ... 88 13）', 'O',
  'medium（E-FIX-04 为递增阈值阶梯，但用途未定）',
  '确认 E-FIX-04 是否有读取点；若为经验/金钱阶梯则可直接结构化'),
]

for name, st, exc, rng, cand, hxs, ev, cf, nxt in doms:
    fn = os.path.join(OUT, {'characters（武将/角色属性表：姓名+攻/防/速/技/智/兵力/HP）':'characters.csv',
        'characters_levelup（每级成长曲线）':'characters-levelup.csv',
        'monsters（敌人数据表：敌将/敌兵属性）':'monsters.csv',
        'items（物品/道具表：名称+效果+价格）':'items.csv',
        'skills（技/术/阵法表：名称+效果+消耗+伤害公式参数）':'skills.csv',
        'money_score（金钱/分数相关常量）':'money-score.csv'}[name])
    with open(fn, 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(DOM_HDR)
        w.writerow([name.split('（')[0], st, exc, rng, '见 excluded_ranges_and_reason',
                    cand, hxs, ev, cf, nxt])
    print(os.path.basename(fn), 'written')