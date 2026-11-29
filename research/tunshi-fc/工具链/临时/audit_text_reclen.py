# C4/B2 收口（三）：pg36-37-records.csv 正本 record_len 分布 —— 文档「232 条 24B」的定案口径
import csv, collections
rows = list(csv.DictReader(open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/文本/pg36-37-records.csv", encoding='utf-8-sig')))
c = collections.Counter(r['record_len'] for r in rows if r['record_len'] != '')
print("256 指针项中 record_len 分布（正本 CSV 口径）:", dict(c.most_common()))
print("24B 条数:", c.get('24', 0), " 20B 条数:", c.get('20', 0), " 合计24+20:", c.get('24',0)+c.get('20',0))
print("record_len 非空行:", sum(c.values()))
