# B2 收口（四）：正本 232 条 24B 记录的唯一性声明复核（文档 220/215/203 种）
import csv
rows = [r for r in csv.DictReader(open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/文本/pg36-37-records.csv", encoding='utf-8-sig')) if r['record_len']=='24']
print("24B 记录数:", len(rows))
print("head6 唯一:", len({r['head6_hex'] for r in rows}))
print("params8 唯一:", len({r['params8_hex'] for r in rows}))
print("tail4 唯一:", len({r['tail4_hex'] for r in rows}))
print("nameSlot6 唯一:", len({r['glyph_slot6_hex'] for r in rows}))
import collections
print("指针步长抽样（相邻 prg_offset 差）:", [int(rows[i+1]['prg_offset_hex'],16)-int(rows[i]['prg_offset_hex'],16) for i in range(6)])
