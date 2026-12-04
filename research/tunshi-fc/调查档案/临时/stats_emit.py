# 只读生成器：从 ROM 直接取字节， emit 数据表/数值/*.csv
# 所有 hex_bytes / hex_sample 字段均由本脚本从 ROM 读出，不由人工转录。
import glob, hashlib, csv, os

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
assert len(data) == 655376
assert hashlib.sha256(data).hexdigest() == '5277e958cc01246efa67cb2ad071713a8fcef8c4138b8ea17c459086bcfbd7da'
prg = data[0x10:]
OUT = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值'

def bank_of(foff):
    return (foff - 0x10) // 0x4000

def cpu_of(foff):
    b = bank_of(foff)
    off = foff - 0x10 - b * 0x4000
    return 0xC000 + off if b == 39 else 0x8000 + off

def hx(foff, n):
    return ' '.join('%02X' % b for b in data[foff:foff + n])

def u16le(foff, n):
    return [data[foff + 2 * i] | (data[foff + 2 * i + 1] << 8) for i in range(n)]

# ---------------------------------------------------------------- 表清单
# (id, file_off, length, kind, semantics, code_refs, status, conf, notes)
T = [
 ('E-FIX-01', 0x9FF51, 31, 'u8 ladder', '3×n 偏移阶梯（索引倍率表，非属性）',
  'bank39 C:E0CC/C:E374/C:EC05 LDA $FF41,X|Y; C:E71D LDY $FF41,X', 'CONFIRMED', 'high',
  '值 0,3,6..90；代码取后作 $6642/$6666 系列缓冲的字节偏移'),
 ('E-FIX-02', 0x9FF70, 35, 'u8 ladder', '6×n 偏移阶梯（索引倍率表，非属性）',
  'bank39 C:E1BE/C:E91E/C:EC80/C:EE0E LDY|LDX $FF60,X|Y; C:C173 LDA $FF60,Y', 'CONFIRMED', 'high',
  '值 0,6,12..204；C:E1C1 起按 6 字节循环写 $66EF'),
 ('E-FIX-03', 0x9FF93, 7, 'code', '软件 BCD 进位修正例程',
  'bank39 C:C195/C:C1A8/C:E932 JSR $FF83', 'CONFIRMED', 'high',
  '38 E9 06 B0 FC 69 06 60 = SEC/SBC #$06/BCS -2/ADC #$06/RTS；三处调用均在地图坐标环($60CC/$60CD/$6120/$6121)与地图精灵($6681/$668D/$6675)'),
 ('E-FIX-04', 0x9E53A, 48, 'u16 LE x24', '递增阈值阶梯（经验/金钱候选，语义未定）',
  '无直接引用（隐式，位于 bank39 同一数据簇）', 'CANDIDATE', 'medium',
  '180..5000 共 24 档；前 16 字节 0x9E52A 是代码(F0 09/AA/A9 90/9D 00 62/60)，故真起点为 0x9E53A'),
 ('E-FIX-05', 0x9E6AA, 8, 'u16 LE x4', 'u16 指针/常量 {1,255,256,255}',
  'bank39 C:E635/C:E63B LDA $E69A,X (X=2*id, INX) -> STA $F1/$F2', 'CONFIRMED', 'low',
  '偶作 (zp),Y 基址，语义未定（值落在 RAM 页 0/1/FF，非 ROM 指针）'),
 ('E-FIX-06', 0x9E8A2, 96, 's8 x96', '有符号增量表，驱动每对象字段',
  'bank39 C:F7C8/C:F7D3 LDA $E892,Y -> CLC/ADC $0550,X / ADC $0540,X / STA', 'CONFIRMED', 'medium',
  '值域 -2..+4；X=对象索引，Y 随标志每次 +1 或 +2'),
 ('E-FIX-07', 0x9E4E9, 6, '3 parallel u8 x3', '3×3 并行小表',
  'bank39 C:E4C0 LDA $E4D9,X / C:E4C6 $E4DA,X / C:E4CC $E4DB,X -> STA $03E5/$03E6/$03E7', 'CONFIRMED', 'medium',
  '三列同为 {6,22,39}；X 由 $A7 在 0..2 循环（INC $A7 / CMP #$03 / BCC / 归零）'),
 ('E-FIX-08', 0x9E458, 21, 'lo/hi byte arrays', 'u16 文本指针表（2 个并行字节数组）',
  'bank39 C:E374 LDA $E448,X -> STA $0318 ; C:E37A LDA $E452,X -> STA $0319', 'CONFIRMED', 'medium',
  'lo 数组 10B @0x9E458，hi 数组 11B @0x9E462；拼合为 $8124/$E124/$4125/$A125/$0126/$9824/$F824/$5825/$B825/$1826，全落 bank39 窗口；分裂点 10/11 存疑'),
 ('E-FIX-09a', 0x9E58E, 16, 'u8 x16', '半字节索引表',
  'bank39 C:E177/C:E1A9 LDA $E57E,X (X = A AND #$0F)', 'CONFIRMED', 'medium',
  '00 19 26 33 00 19 26 00 19 00 19 00 00 00 00 00'),
 ('E-FIX-09b', 0x9E59E, 48, '8B x6 records', '6 条 8 字节记录 {v0..v5,00,00}',
  'bank39 C:E112 $E58D,X / C:E117 $E595,X / C:E140 $E5A5,X / C:E145 $E5AD,X / C:E14A $E5B5,X', 'CANDIDATE', 'medium',
  '记录样例 0F 19 23 32 50 64 00 00 / 0F 19 1E 32 46 5A 00 00 / 10 14 1E 32 50 64 00 00 / 0A 14 1E 32 50 78 00 00 / 0A 0F 19 28 3C 5A 00 00 / 0A 0F 19 28 46 64 00 00；引用基址均为"记录起点-1"'),
 ('B11-01', 0x2C943, 32, 'u8 x32', '32 项非线性递增等级/换算表',
  'bank11 C:8703 SEC / SBC $8933,Y (Y 来自 LDA ($C5),Y @Y=3)', 'CONFIRMED', 'medium',
  '0,1,2..12,14,15,16,18,19,20,22,24,27,30,35,40,48,60,80,126,127,254,255；用于把 0..7 的小索引换算成大间隔值，疑似伤害/防御折算'),
 ('B11-02', 0x2C929, 7, 'u8 x7', '位掩码表',
  'bank11 惯用法（AND 掩码）', 'CONFIRMED', 'high', '02 04 08 10 20 40 80'),
 ('B11-03', 0x2C930, 7, 'u8 x7', '位掩码×3 表',
  'bank11 惯用法', 'CONFIRMED', 'high', '03 06 0C 18 30 60 C0'),
 ('B11-04', 0x2C937, 8, 'u8 x8', '等差表 step 12',
  'bank11', 'CONFIRMED', 'high', '00 0C 18 24 30 3C 48 54'),
 ('B11-05', 0x2C93F, 8, 'u8 x8', '等差表 step 12（续）',
  'bank11', 'CONFIRMED', 'high', '18 24 30 3C 48 54 60 6C'),
 ('B11-06', 0x2C963, 6, 'u8 x6', '等差表 step 7',
  'bank11', 'CONFIRMED', 'high', '00 07 0E 15 1C 23 2A'),
 ('B11-07', 0x2C969, 0x100, 'u16 LE x~105', '16-bit 递减表（用途未定，疑似定标/正弦）',
  'bank11 C:862E/C:8633 LDA $8959,Y / $895A,Y (Y=2*zp$C3) -> STA $0720/$0724', 'CANDIDATE', 'low',
  '首几项 12586,14172,13980,13799,13660,13499,13314,13170,13034,12906,12785,12672,12564,12476...'),
 ('B11-08', 0x2CA54, 64, 'u16 LE x32', '32 项升序跳转/指针表',
  'bank11 C:811A/C:8123 (间接跳转)', 'CONFIRMED', 'medium',
  '目标 $8A3E,$8DBF,$901F,$915F,$94F4,$96E2,$98BA,$9B81,$9D1F,$9FCA,$A1FB,$A275,$A5DC,$A609,$A686,$A9E8,$ABA7,$AE5F,$B1D4,$B31E,$B39E,$B54B,$B74A,$B98F,$B9EE,$BA8A,$BAD3,$BB8D,$BD45,$BD50,$BD60,$BD7A'),
 ('B20-01', 0x52D10, 45, 'u8 x45', 'MMC3 8KB 页分配表',
  'bank20 C:9EFA/C:A025 LDA $AD00,X (前有 JSR $C6FE) -> LSR A x6 -> STA $06', 'CONFIRMED', 'high',
  '0C 16 22 2A 04 0D 18 23 2C 02 11 1C 26 2E 01 06 10 0A 15 1B 25 2B 2D 30 08 29 2F 1F 2F 0F 1A 27 1D FF 05 13 09 19 FF 17 21 1E 07 12 0E 24 FF FF'),
 ('B20-02', 0x51C77, 16, 'u8 x16', '每实体查表（实体->属性行）',
  'bank20 C:9B12 LDY $6770,X ; C:9B15 LDA $9C67,Y ; CMP #$01', 'CONFIRMED', 'medium',
  '01 01 01 01 01 00 00 00 00 00 00 00 00 00 01 00；X=$78 循环 0..5，$6770 为 RAM 每实体状态索引'),
 ('B20-03', 0x51C97, 48, 'u8 x48', '精灵增量表（与 bank30 $BB66 同源重复）',
  'bank20 C:9B79 区域（$6770,X 索引）', 'CONFIRMED', 'medium',
  '02 04 06 06 08 03 05 06 08 0A 04 04 06 08 0A 02 04 06 08 04 00 08 08 0C 08 10 10 18 20 30 08 0C 10 08 10 06 08 10 0C 08 04 08 08 04 14 08 0C 10 04 08 08 20'),
 ('B20-04', 0x51458, 32, 'u8 x32', '位组合表（方向/移动标志）',
  'bank20 C:9389/C:93A7 LDA $9448,X', 'CONFIRMED', 'low',
  '00 00 00 01 00 00 01 01 00 00 01 01 00 01 01 01 | 00 01 20 00 21 00 01 20 01 20 21 00 21 01 20 21'),
 ('B20-05', 0x517B2, 64, 'u8 x64', '屏幕坐标表（全为 0x10 倍数）',
  'bank20 C:9747/C:98C4 LDA $97A2,X', 'CONFIRMED', 'medium',
  '90 90 90 90 50 50 60 50 50 A0 A0 90 A0 A0 60 60 ... 值域 0x40-0xB0'),
 ('B30-01', 0x7BB76, 128, 'u8 x128', '精灵增量表（与 bank20 $9C87 同源）',
  'bank30 C:9A36 CMP $BB66,Y ; C:B5FF/C:B6C2 ADC $BB66,Y', 'CONFIRMED', 'medium',
  '00 02 04 06 06 08 03 05 06 08 0A 04 04 06 08 0A 02 04 06 08 04 00 08 08 0C 08 10 10 18 20 30 08 0C 10 08 10 06 08 10 0C 08 04 08 08 04 14 08 0C 10 04 08 08 20 后随大段 00 与少量 80'),
 ('B30-02', 0x7BBFD, 16, 'u8 x16', '精灵增量表',
  'bank30 C:984B/C:9A74/C:9C86 (abs,X)', 'CONFIRMED', 'low', 'FD FB F7 EF 08 0A 0C 0E 00 10 14 00 00 00 16 00'),
 ('B17-01', 0x45E30, 64, 'u16 LE ptr', 'u16 指针表，每项指向 768B 块',
  'bank17 C:9D5A ASL A/TAY ; C:9D5C LDA $9E20,Y -> $F1 ; C:9D62 LDA $9E20,Y -> $F2 ; JSR $C759 后拷 768B 至 $6200', 'CONFIRMED', 'medium',
  '00 80 30 83 60 86 90 89 C0 8C 0A 0F 14 1E 28 00 ...'),
 ('B17-02', 0x464CE, 32, 'lo/hi pair', '帧名/指针表对',
  'bank17 C:A4AA LDA $A4BE,Y -> $0B ; C:A4AF LDA $A4C0,Y -> $0C (Y=(idx&1)^1)', 'CONFIRMED', 'medium',
  'lo 70 30 0E 0F 20 B8 20 B8... / hi 0E 0F 20 B8 20 B8...'),
 ('B17-03', 0x4685B, 16, 'u8 x16', '等差表',
  'bank17 C:A3FA abs,X', 'CONFIRMED', 'medium', '63 69 6F 81 93 A5 B7 BD C3 CF DB E5 EF F9 03 03'),
 ('B17-04', 0x468C3, 16, 'u8 x16', '近常量表',
  'bank17 C:A402 abs,X', 'CONFIRMED', 'medium', 'B8×14 后跟 B9 B9'),
 ('B17-05', 0x46616, 64, 's8 cluster', '精灵 X/Y 增量簇',
  'bank17 C:A5B6/C:A5E3 ADC $A633/Y -> $0200,X ; C:A5C6/C:A5D0 $A63F,Y -> $0203,X ; C:A5F3/C:A5FD $A62A,Y', 'CONFIRMED', 'medium',
  '01 01 01 01 01 01 01 F9 F9 00 00 F0 00 00 F0 04 E4 00 00 00 10 ...'),
 ('TXT-B12-01', 0x31898, 0x50, 'tile-code text', 'bank12 菜单/记录码界面字符串表（8 瓦片=2 汉字定长记录 + 00 终止）',
  'bank12（代码稀疏，ctrl 13.8/KB）', 'CONFIRMED', 'medium',
  '见 menu-strings.csv；语义为"记录码"录入界面候选字符集'),
 ('TXT-B13-01', 0x3448A, 0x200, 'tile-code text', 'bank13 含控制码的脚本文本',
  'bank13（banks.csv 定性"代码候选"）', 'CANDIDATE', 'low',
  '记录内常见 19 19 前缀、02 05 控制码、66 67 结束码；典型记录 8 字节'),
]

hdr = ['table_id','file_offset_hex','file_offset_dec','file_offset_end_hex','cpu_addr','bank',
       'length_bytes','record_kind','record_len_bytes','record_count','hex_bytes_sample',
       'decoded_summary','field_semantics','code_references','status','confidence','notes']

def dec_summary(kind, foff, ln):
    if kind.startswith('u16 LE'):
        n = ln // 2
        v = u16le(foff, min(n, 12))
        return 'u16LE[%d..]=%s' % (n, v)
    if kind.startswith('u8 ladder'):
        v = list(data[foff:foff+ln])
        return 'u8=%s' % v[:16]
    if kind.startswith('u8 x'):
        v = list(data[foff:foff+ln])
        return 'u8=%s' % v[:16]
    if kind.startswith('s8'):
        v = [b - 256 if b > 127 else b for b in data[foff:foff+ln]]
        return 's8=%s' % v[:16]
    return ''

rows = []
for (tid, foff, ln, kind, sem, refs, st, cf, note) in T:
    b = bank_of(foff)
    rows.append({
        'table_id': tid,
        'file_offset_hex': '0x%05X' % foff,
        'file_offset_dec': foff,
        'file_offset_end_hex': '0x%05X' % (foff + ln - 1),
        'cpu_addr': '$%04X' % cpu_of(foff),
        'bank': b,
        'length_bytes': ln,
        'record_kind': kind,
        'record_len_bytes': {'u16 LE x24':2,'u16 LE x4':2,'u16 LE x32':2,'u16 LE x~105':2,
                             'u16 LE ptr':2,'lo/hi pair':2,'lo/hi byte arrays':1}.get(kind, 1),
        'record_count': {'u16 LE x24':24,'u16 LE x4':4,'u16 LE x32':32,'u16 LE x~105':105,
                         'u16 LE ptr':32,'lo/hi pair':16,'lo/hi byte arrays':11}.get(kind, ln),
        'hex_bytes_sample': hx(foff, min(ln, 48)),
        'decoded_summary': dec_summary(kind, foff, ln),
        'field_semantics': sem,
        'code_references': refs,
        'status': st,
        'confidence': cf,
        'notes': note,
    })

with open(os.path.join(OUT, 'located-tables.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=hdr)
    w.writeheader(); w.writerows(rows)
print('located-tables.csv rows =', len(rows))